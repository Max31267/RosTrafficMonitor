namespace RTN;

// Repeatable offline workload. Measures allocations on the caller thread after
// loading a range, not total working set or background/UI rendering costs.
static class MaintenanceBench
{
    [DllImport("kernel32.dll")]
    static extern bool GetProcessIoCounters(IntPtr process,out IoCounters counters);
    [StructLayout(LayoutKind.Sequential)]
    struct IoCounters { public ulong Reads,Writes,Other,ReadBytes,WriteBytes,OtherBytes; }

    public static int Run()
    {
        using var output = new StreamWriter("benchmark.log") { AutoFlush = true };
        try
        {
            foreach (int n in new[] { 1000, 25000, 100000, 500000 })
            {
                Home = Path.Combine(Path.GetTempPath(), "rtn-bench-" + Guid.NewGuid());
                Directory.CreateDirectory(Home);
                try { RunSize(n, output); }
                finally
                {
                    foreach (var name in new[] { "traffic.db", "traffic.db-wal", "traffic.db-shm", "journal.json", "bureau.json" })
                        File.Delete(FileAt(name));
                    if (!Directory.EnumerateFileSystemEntries(Home).Any()) Directory.Delete(Home);
                }
            }
            return 0;
        }
        catch (Exception ex)
        {
            output.WriteLine(ex);
            return 1;
        }
    }

    static void RunSize(int n, TextWriter output)
    {
        output.WriteLine($"Rows {n}");
        using (var db = new Store())
        {
            long clock = Now / 60 * 60;
            Dictionary<Key, Volume> batch = new();
            for (int i = 0; i < n; i++)
            {
                batch[new(clock - i / 50 * 60, i % 2 == 0 ? "US" : "RU", "app" + (i % 50) + ".exe")] = new(1000, 200);
                if (batch.Count < 10000 && i < n - 1) continue;
                db.Write(batch, new());
                batch.Clear();
            }
        }

        var o = new Options { Quiet = true, Configured = false };
        var startup = Stopwatch.StartNew();
        using var engine = new Engine(o);
        output.WriteLine($"Engine startup {startup.Elapsed.TotalMilliseconds:F1} ms");
        var vm = new Dashboard(engine, o);
        long expected = 1200L * n;
        if (engine.Current.Totals.All.Web.Total != expected) throw new InvalidDataException("Archive sum");

        long Measure(string name, Action run)
        {
            run();
            run();
            var samples = new double[15];
            var sw = new Stopwatch();
            long start = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < samples.Length; i++)
            {
                sw.Restart();
                run();
                sw.Stop();
                samples[i] = sw.Elapsed.TotalMilliseconds;
            }
            long bytes = (GC.GetAllocatedBytesForCurrentThread() - start) / samples.Length;
            Array.Sort(samples);
            output.WriteLine($"{name} · {bytes} B/call · {samples[samples.Length / 2]:F4} ms median");
            return bytes;
        }

        foreach (int period in new[] { 2, 7 })
        {
            vm.Period = period;
            var query = Stopwatch.StartNew();
            do
            {
                vm.Update();
                if (vm.Loading) Thread.Sleep(10);
            } while (vm.Loading && query.Elapsed.TotalSeconds < 90);
            if (vm.Loading || vm.Total.Total != (period == 7 ? expected : engine.Current.Totals.Today.Web.Total))
                throw new InvalidDataException($"Period {period} / {vm.Status}");
            output.WriteLine($"Range {period} · {query.Elapsed.TotalMilliseconds:F1} ms first read incl. polling");
            Measure(period == 7 ? "All" : "Today", () => { engine.Publish(); vm.Update(); });
        }
        vm.Release();
        o.DataCache=true;
        var indexRead=Stopwatch.StartNew();
        do {
            vm.Update(6);
            if(vm.Loading)Thread.Sleep(1);
        }while(vm.Loading && indexRead.Elapsed.TotalSeconds<90);
        if(vm.Loading || vm.Total.Total!=expected)throw new InvalidDataException("Index cold");
        var first=indexRead.Elapsed.TotalMilliseconds;
        vm.Release();
        indexRead.Restart();
        vm.Update(6);
        var warm=indexRead.Elapsed.TotalMilliseconds;
        if(vm.Loading || vm.history.Cache.Hits==0 || vm.Total.Total!=expected)
            throw new InvalidDataException("Index warm");
        output.WriteLine($"Index (data only) cold {first:F2} ms, cached {warm:F3} ms, estimated cache {vm.history.Cache.Bytes} bytes");
        vm.ClearCache();
        using var proc=Process.GetCurrentProcess();
        foreach(var label in new[]{"first","repeat"})
        {
            vm.Release();
            proc.Refresh();
            var cpu=proc.TotalProcessorTime;
            GetProcessIoCounters(proc.Handle,out var io);
            var timer=Stopwatch.StartNew();
            do{vm.Update(12);if(vm.Loading)Thread.Sleep(1);}while(vm.Loading && timer.Elapsed.TotalSeconds<90);
            if(vm.Loading)throw new TimeoutException("calendar");
            var cache=vm.history.Cache;
            var summary=cache.Lookup<CalendarStats.Summary>("summary");
            if(summary==null){
                summary=CalendarStats.Calculate(vm.Web,default);
                cache.Put("summary",summary,1024+64L*summary.Hours.Count);
            }
            timer.Stop();proc.Refresh();
            GetProcessIoCounters(proc.Handle,out var after);
            if(summary.Hours.Values.Sum()!=expected)throw new InvalidDataException("calendar total");
            output.WriteLine($"Calendar {label} {timer.Elapsed.TotalMilliseconds:F2} ms CPU {(proc.TotalProcessorTime-cpu).TotalMilliseconds:F2} ms read {after.ReadBytes-io.ReadBytes} B WS {proc.WorkingSet64/1048576d:F1} MiB");
        }
        vm.ClearCache();o.DataCache=false;
        Measure("Goals", () =>
        {
            if (AchievementService.Goals(vm, o).Count != 67) throw new InvalidDataException("Goal count");
        });
        vm.Release();
        var service = new NotificationService();
        var journal = new Journal();
        long background = Measure("Background", () =>
        {
            engine.Publish();
            vm.RefreshLive();
            service.Evaluate(vm, o, journal, _ => { }, false);
        });
        if (background > 1_000_000) throw new InvalidDataException("Background allocations exceed 1 MB/tick");
    }
}
