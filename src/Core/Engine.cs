using Microsoft.Win32;
using System.Net.NetworkInformation;

namespace RTN;

sealed partial class Engine : IDisposable
{
    public readonly Network Net = new();
    public readonly Geo Geo = new();
    public readonly SiteMeter Sites = new();
    public double[] SiteSeries(string name){lock(gate)return Sites.Recent(name,Now);}
    public string ArchiveError="";
    public void ClearSites()
    {
        lock(writing)
        {
            SiteHistory.Delete();
            if(options.RecordSites)SiteHistory.Prepare();
            lock(gate)Sites.Clear();
            CacheGeneration++;
            ArchiveError="";
        }
    }
    public void SiteMode(bool record)
    {
        lock(writing)
        {
            if(record)SiteHistory.Prepare();
            // Stop routing new observations to disk before flushing the last batch.
            SiteHistory? final=null;
            lock(gate)
            {
                if(!record)final=Sites.Drain();
                Sites.Configure(record);
            }
            if(final!=null)
            {
                try{final.Save();ArchiveError="";}
                catch
                {
                    lock(gate){Sites.Retry(final);Sites.Configure(true);}
                    ArchiveError="Не удалось сохранить данные. Запись остаётся включённой.";
                    throw;
                }
            }
            options.RecordSites=record;
            CacheGeneration++;
            if(record)SaveSites();
        }
    }
    void SaveSites()
    {
        SiteHistory? batch;
        lock(gate)batch=Sites.Drain();
        if(batch==null)return;
        try{batch.Save();ArchiveError="";}
        catch(Exception ex)
        {
            lock(gate)Sites.Retry(batch);
            ArchiveError="История сайтов · "+ex.GetType().Name;
        }
    }
    public SiteHistory.Result ReadSites(long from,long until,bool sessionOnly,string? detail=null,CancellationToken cancel=default)
    {
        lock(writing)
        {
            cancel.ThrowIfCancellationRequested();
            SiteHistory snapshot;
            lock(gate)snapshot=Sites.Snapshot();
            // The run identifier, rather than a wall-clock minute, selects a session.
            return snapshot.Read(sessionOnly?0:from-from%60,until,sessionOnly,detail,cancel);
        }
    }
    readonly Owners owners = new();
    readonly Options options;
    readonly CancellationTokenSource stop = new();
    readonly Store store = new();
    public volatile int CacheGeneration;
    CounterBook book;
    Timeline timeline;
    readonly Dictionary<PeakKey,long> recentRates=new();
    public void MergeRates(Dictionary<string,long> dest,int kind,long start,long end)
    {
        lock(accounting)
            foreach(var (k,v) in recentRates)
                if(k.Kind==kind && k.Time>=start && k.Time<end)
                    dest[k.Name]=Math.Max(dest.GetValueOrDefault(k.Name),v);
    }
    readonly Dictionary<long, long[]> peakChanges = new();
    readonly Dictionary<Key, Volume> changed = new();
    readonly Dictionary<Key, Volume> hot = new();
    readonly Dictionary<long, long> minutes = new();
    Dictionary<Key, Volume> second = new(), spare = new();
    // gate protects ingestion only. No SQLite operation runs under gate.
    readonly Lock gate = new(), accounting = new(), writing = new();
    readonly Task capture, reader, tick;
    Task save = Task.CompletedTask, geoUpdate = Task.CompletedTask;
    Task manualGeo=Task.CompletedTask;
    internal Task InstallRequested(string? file)
    {
        if(file==null && options.Offline)throw new InvalidOperationException("Автономный режим");
        if(!manualGeo.IsCompleted)throw new InvalidOperationException("База загружается");
        var token=file==null?options.OnlineToken:default;
        return manualGeo=Task.Run(()=>Geo.Install(file,token));
    }
    internal void ReleaseDesktop()
    {
        lock(gate){Sites.Visible=false;Sites.Items=[];}
        GC.Collect(2,GCCollectionMode.Optimized,false);
    }
    public volatile Snapshot Current = Snapshot.Empty;
    public volatile string Error = "", WriteError = "", OwnerError = "";
    int restart = 1;
    long session, boundary, streak, last, revision;
    long sampled = Stopwatch.GetTimestamp();
    public Engine(Options o)
    {
        options = o;
        Sites.Visible = false;
        Sites.Configure(false);
        try
        {
            if(o.RecordSites || File.Exists(FileAt("sites.db")))SiteHistory.Prepare();
            Sites.Configure(o.RecordSites);
        }
        catch(Exception ex){ArchiveError="Архив не открыт · "+ex.GetType().Name;}
        // Preserve the full existing database at upgrade. Expiration runs in daily maintenance.

        last = Now;
        session = boundary = store.FreshSession(last);
        book = new(store, last, session);
        timeline = new(store.Peaks(), book.Coverage);
        Current = new(last, [], 0, session, book.Get(last), timeline, 0, 0, 0);
        sampled = Stopwatch.GetTimestamp();
        Net.Selected = o.Ids;
        Net.Paused = !o.Configured;
        NetworkChange.NetworkAddressChanged += Change;
        SystemEvents.PowerModeChanged += Power;
        capture = Task.Run(Capture);
        reader = Task.Run(async () =>
        {
            try { await Consume(); }
            catch (Exception ex)
            {
                Error = "Обработка остановлена · " + ex.GetType().Name;
                Net.Paused = true;
                Restart();
            }
        });
        tick = Task.Run(Timer);
    }

    async Task Capture()
    {
        long update = 0, refresh = 0, lastSeen = 0;
        try
        {
            while (!stop.IsCancellationRequested)
            {
                bool reset = Interlocked.Exchange(ref restart, 0) == 1;
                if (reset || (!Net.Paused && Now >= refresh))
                {
                    Net.Refresh(reset);
                    refresh = Now + 5;
                }
                if (Net.Active && Net.Seen != lastSeen)
                {
                    lastSeen = Net.Seen;
                    try { owners.Refresh(); OwnerError = ""; }
                    catch (Exception ex) { OwnerError = "IP Helper · " + ex.GetType().Name; }
                }
                if (!options.Offline && options.AutoGeo && Now >= update && geoUpdate.IsCompleted)
                {
                    update = Now + 3600;
                    if (!Geo.Date.StartsWith(DateTime.UtcNow.ToString("yyyy-MM")))
                        geoUpdate = Task.Run(UpdateGeo);
                }
                await Task.Delay(1000, stop.Token);
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        catch (Exception ex) { Error = "Capture · " + ex.GetType().Name; }
        finally { Net.Stop(); }
    }

    async Task UpdateGeo()
    {
        try { await Geo.Install(online:options.OnlineToken); }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        catch (Exception ex) { Geo.Error = "GeoIP · " + ex.GetType().Name; }
    }

    async Task Consume()
    {
        var input=Net.Queue.Reader;
        var batch=new (Frame Frame,string Country,string Name)[64];
        while(await input.WaitToReadAsync().ConfigureAwait(false))
        {
            int n=0;
            while(n<batch.Length && input.TryRead(out var frame))
            {
                var socket=frame.Socket;
                if(n>0 && socket==batch[n-1].Frame.Socket)
                    batch[n]=(frame,batch[n-1].Country,batch[n-1].Name);
                else batch[n]=(frame,Geo.Find(socket.Remote),owners.Get(socket));
                n++;
            }
            lock(gate)
            {
                for(int i=0;i<n;i++)
                {
                    var (f,cc,name)=batch[i];
                    if(f.Generation!=Net.Generation)continue;
                    var v=f.Incoming?new Volume(f.Size,0):new Volume(0,f.Size);
                    if(options.RecordTraffic)
                    {
                        var key=new Key(Math.Max(session,f.Time-f.Time%60),cc,name);
                        ref Volume counter=ref CollectionsMarshal.GetValueRefOrAddDefault(second,key,out _);
                        counter+=v;
                    }
                    try{Sites.Add(f,v,cc=="LAN");}
                    catch(Exception ex){Error="Sites · "+ex.GetType().Name;}
                }
            }
            Array.Clear(batch,0,n);
        }
    }

    async Task Timer()
    {
        long flush = Now;
        DateTime day = DateTime.Today;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            while (await timer.WaitForNextTickAsync(stop.Token))
            {
                try
                {
                    Publish();
                    if ((Now - flush >= 10 || day != DateTime.Today) && save.IsCompleted)
                    {
                        bool rollover = day != DateTime.Today;
                        flush = Now;
                        save = Task.Run(() =>
                        {
                            try
                            {
                                if (rollover) Compact(); else Flush();
                                WriteError = "";
                                if (rollover) day = DateTime.Today;
                            }
                            catch (Exception ex) { WriteError = "SQLite · " + ex.GetType().Name; }
                        });
                    }
                }
                catch (Exception ex) { Error = "Tick · " + ex.GetType().Name; }
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
    }

    void Change(object? s, EventArgs e) => Restart();
    void Power(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
            Restart();
    }

    public void Restart()
    {
        Net.Selected = options.Ids;
        Interlocked.Exchange(ref restart, 1);
    }

    public void Pause(bool pause)
    {
        Net.Paused = pause;
        Restart();
    }


    internal void Publish()
    {
        lock (accounting)
        {
            long now = Now, stamp = Stopwatch.GetTimestamp();
            double elapsed = Math.Max(.001, Stopwatch.GetElapsedTime(sampled, stamp).TotalSeconds);
            sampled = stamp;
            lock (gate)
            {
                (second, spare) = (spare, second);
                Sites.Publish(now, elapsed,Net.Active && !Net.Paused);
            }
            Row[] live=spare.Count==0?[]:new Row[spare.Count];
            Row[] raw=options.Level>=2 && options.Events && spare.Count>0?new Row[spare.Count]:[];
            int pos = 0;
            var bytes = new Volume[4];
            foreach (var (source, v) in spare)
            {
                var k = source.T < boundary ? source with { T = boundary } : source;
                hot[k] = changed[k] = hot.GetValueOrDefault(k) + v;
                var row = new Row(k, v);
                book.Add(row);
                bytes[row.Cat] += v;
                if(raw.Length!=0)raw[pos]=row;
                live[pos++] = new(k, v.PerSecond(elapsed));
            }
            if (pos != 0) revision++;
            spare.Clear();
            if (options.RecordTraffic && Net.Active && !Net.Paused && now - last is > 0 and <= 2)
            {
                for (long t = last; t < now; t++)
                {
                    long m = t - t % 60;
                    minutes[m] = book.Observe(m);
                    timeline.Observe(m, minutes[m]);
                    streak++;
                }
            }
            else if (!options.RecordTraffic || !Net.Active || Net.Paused || now - last > 2) streak = 0;
            book.Rewards.Tick(live,book.Today(now),streak,bytes[0].Total+bytes[1].Total+bytes[2].Total>0,elapsed);
            last = now;
            var foreign = bytes[1];
            for (int i = 0; i < 4; i++) bytes[i] = bytes[i].PerSecond(elapsed);
            long bucket = Math.Max(session, now - now % 3600);
            var max = timeline.Previous(bucket);
            bool updated = false;
            for (int i = 0; i < 5; i++)
            {
                long rate = i < 4 ? bytes[i].Total : bytes[0].Total + bytes[1].Total + bytes[2].Total;
                if (rate > max[i]) { max[i] = rate; updated = true; }
            }
            EntityRates.Collect(live,Math.Max(session,now-now%60),recentRates);
            if (updated) peakChanges[bucket] = max;
            timeline.Record(new(now, bytes, foreign), bucket, max);
            var fast = timeline.LastMinute(now);
            Current = new(now, live, streak, session, book.Get(now), timeline, fast.down, fast.bytes, revision){Intervals=raw};
        }
    }

    // The archive query ends before Cut. Rows at or after Cut are absolute
    // values, even if an earlier checkpoint already persisted some of them.
    public (long Cut, Row[] Rows) Window()
    {
        lock (accounting) return (boundary, hot.Select(x => new Row(x.Key, x.Value)).ToArray());
    }

    internal void Flush()
    {
        lock (writing)
        {
            SaveSites();
            Dictionary<long, long[]> p;
            Dictionary<Key, Volume> b;
            Dictionary<long, long> m;
            Dictionary<PeakKey,long> rates;
            long cut;
            lock (accounting)
            {
                rates=new(recentRates);
                p = new(peakChanges);
                b = new(changed);
                m = new(minutes);
                cut = Math.Max(boundary, last - last % 60 - 60);
            }
            if (b.Count + m.Count + p.Count != 0) store.Write(b, m, p,rates);
            lock (accounting)
            {
                foreach (var (t, arr) in p)
                    if (peakChanges[t] == arr) peakChanges.Remove(t);
                foreach (var (k, v) in b)
                    if (changed[k] == v) changed.Remove(k);
                foreach (var (k, n) in m)
                    if (minutes[k] == n) minutes.Remove(k);
                foreach (var k in changed.Keys) cut = Math.Min(cut, k.T);
                if (cut <= boundary) return;
                foreach(var (key,value) in recentRates)
                    if(rates.GetValueOrDefault(key)!=value)cut=Math.Min(cut,key.Time);
                boundary = cut;
                foreach(var key in recentRates.Keys.Where(k=>k.Time<cut).ToArray())recentRates.Remove(key);
                foreach (var k in hot.Keys.Where(k => k.T < cut).ToArray()) hot.Remove(k);
            }
        }
    }

    public bool TryWindow(out (long Cut, Row[] Rows) result)
    {
        result = default;
        if (!accounting.TryEnter()) return false;
        try { result = Window(); return true; }
        finally { accounting.Exit(); }
    }

    void Compact()
    {
        lock (writing)
            lock (accounting)
            {
                Flush();
                store.Compact(options.Keep);
                SiteHistory.Expire(options.SiteKeep,DateTime.Today);
                var next = new CounterBook(store, Now, session, Current.Totals.BeforeSession);
                next.Rewards.Carry(book.Rewards);
                timeline.Refresh(store, next.Coverage);
                CacheGeneration++;
                book = next;
                revision++;
            }
    }

    public void Reset(bool clearSites=true)
    {
        lock (writing)
            lock (accounting)
            {
                if(clearSites)ClearSites();
                store.Reset();
                CacheGeneration++;
                var next = new CounterBook(store, Now, Now);
                lock (gate)
                {
                    Net.ResetGeneration();
                    second.Clear();
                    spare.Clear();
                    session = boundary = last = Now;
                }
                book = next;
                timeline = new(new(), new());
                hot.Clear();
                changed.Clear();
                recentRates.Clear();
                peakChanges.Clear();
                minutes.Clear();
                streak = 0;
                sampled = Stopwatch.GetTimestamp();
                Current = new(last, [], 0, session, book.Get(last), timeline, 0, 0, ++revision);
            }
    }

    public void Dispose()
    {
        NetworkChange.NetworkAddressChanged -= Change;
        SystemEvents.PowerModeChanged -= Power;
        stop.Cancel();
        Geo.Cancel();
        try
        {
            Task.WaitAll(capture, reader, tick);
            Task.WaitAll(save, geoUpdate);
            try{manualGeo.GetAwaiter().GetResult();}catch(Exception){/* reported by Geo */}
            Publish();
            Flush();
        }
        finally
        {
            store.Dispose();
            Geo.Dispose();
            stop.Dispose();
        }
    }
}
