namespace RTN;
static class Check
{
    public static int Run()
    {
        Home = Path.Combine(Path.GetTempPath(), "rtn-check-" + Guid.NewGuid());
        Directory.CreateDirectory(Home);
        try
        {
            var log = new List<string>();
            var proc = Process.GetCurrentProcess();
            using var engine = new Engine(new Options { Configured = true });
            engine.Sites.Visible = true;
            if (File.Exists("test.zip"))
            {
                using (var z = new System.IO.Compression.GZipStream(File.OpenRead("test.zip"), System.IO.Compression.CompressionMode.Decompress))
                using (var f = File.Create(FileAt("test.mmdb")))
                    z.CopyTo(f);
                engine.Geo.Install(FileAt("test.mmdb")).GetAwaiter().GetResult();
            }

            Thread.Sleep(2100);
            if (!engine.Net.Active)
                throw new IOException("Npcap: " + engine.Net.Fault + " / " + Network.Installed);
            void Measure(Action action, string phase)
            {
                proc.Refresh();
                var start = proc.TotalProcessorTime;
                long seen = engine.Net.Seen;
                var w = Stopwatch.StartNew();
                action();
                proc.Refresh();
                log.Add($"{phase} {w.Elapsed.TotalSeconds:F2}s CPU {(proc.TotalProcessorTime - start).TotalSeconds * 100 / Environment.ProcessorCount / w.Elapsed.TotalSeconds:F3}% WS {proc.WorkingSet64 / 1048576d:F1} MiB IP {engine.Net.Seen - seen}");
            }

            Measure(() => Thread.Sleep(12000), "idle");
            Measure(() =>
            {
                using var client = new System.Net.Http.HttpClient();
                var bytes = client.GetByteArrayAsync("https://download.db-ip.com/free/dbip-country-lite-" + DateTime.UtcNow.ToString("yyyy-MM") + ".mmdb.gz").GetAwaiter().GetResult();
                log.Add("download " + bytes.Length);
            }, "DB-IP");
            Thread.Sleep(6100);
            engine.Pause(true);
            for (int i = 0; i < 40 && engine.Net.Active; i++)
                Thread.Sleep(100);
            Thread.Sleep(1500);
            using var archive = new Store(true);
            var (cut, hot) = engine.Window();
            var h = archive.Read(until:cut).Concat(hot).ToArray();
            log.Add("DB-IP site bytes " + engine.Sites.Items.Where(x => x.Name=="db-ip.com").Sum(x=>x.Total.Total));
            log.Add($"OS {engine.Net.WindowsBytes} captured {engine.Net.Seen} ledger {h.SumV().Total} lost {engine.Net.Lost} dropped {engine.Net.Dropped} identified {h.Where(r => r.K.App != "").SumV().Total} countries {h.Select(r => r.K.Country).Distinct().Count()}");
            File.WriteAllLines("check.log", log);
            return h.SumV().Total == engine.Net.Seen ? 0 : 2;
        }
        catch (Exception ex)
        {
            File.WriteAllText("check.log", ex.ToString());
            return 1;
        }
    }
}

