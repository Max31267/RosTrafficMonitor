namespace RTN;

readonly record struct Sample(long Time, Volume[] Values, Volume ForeignBytes);

// The hot path writes one slot per tick. Only a visible graph asks for a copy.
sealed class Timeline
{
    readonly Lock sync = new();
    readonly Sample[] ring = new Sample[3600];
    int head, count;
    readonly Dictionary<long, long[]> peaks;
    readonly Dictionary<long, long> coverage;
    public Timeline(Dictionary<long, long[]> peaks, Dictionary<long, long> coverage)
    {
        this.peaks = peaks;
        this.coverage = new(coverage);
    }
    public TimelineDelta Delta(long since,long session)
    {
        lock(sync)
        {
            long hour=since-since%3600,minute=since-since%60;
            if(since==0 || Now-since>3600)return new(Recent(1),new(peaks),new(coverage));
            Dictionary<long,long[]> latestPeaks=new();
            Dictionary<long,long> latestCoverage=new();
            long until=Now;
            if(session>=hour && peaks.TryGetValue(session,out var sessionPeak))latestPeaks[session]=sessionPeak;
            for(long t=hour;t<=until;t+=3600)
                if(peaks.TryGetValue(t,out var peak))latestPeaks[t]=peak;
            for(long t=minute;t<=until;t+=60)
                if(coverage.TryGetValue(t,out var value))latestCoverage[t]=value;
            return new(Recent(since+1),latestPeaks,latestCoverage);
        }
    }
    public void Apply(TimelineDelta delta)
    {
        lock(sync)
        {
            foreach(var pair in delta.Peaks)peaks[pair.Key]=pair.Value;
            foreach(var pair in delta.Coverage)coverage[pair.Key]=pair.Value;
            foreach(var sample in delta.Samples)
            {
                if(count>0 && Back(0).Time>=sample.Time)continue;
                ring[head]=sample;head=(head+1)%ring.Length;count=Math.Min(ring.Length,count+1);
            }
        }
    }
    public void Observe(long t, long seconds)
    {
        lock (sync) coverage[t] = seconds;
    }
    public void Record(Sample s, long bucket, long[] max)
    {
        lock (sync)
        {
            ring[head] = s;
            head = (head + 1) % ring.Length;
            count = Math.Min(ring.Length, count + 1);
            peaks[bucket] = max;
        }
    }
    public long[] Previous(long bucket)
    {
        lock (sync) return peaks.TryGetValue(bucket, out var max) ? (long[])max.Clone() : new long[5];
    }
    public void Refresh(Store store, Dictionary<long, long> observed)
    {
        var next = store.Peaks();
        lock (sync)
        {
            peaks.Clear();
            foreach (var x in next) peaks.Add(x.Key, x.Value);
            coverage.Clear();
            foreach (var x in observed) coverage.Add(x.Key, x.Value);
        }
    }
    Sample Back(int i) => ring[(head - 1 - i + ring.Length) % ring.Length];
    public Sample[] Recent(long since)
    {
        lock (sync)
        {
            int n = 0;
            while (n < count && Back(n).Time >= since) n++;
            var result = new Sample[n];
            for (int i = 0; i < n; i++) result[n - 1 - i] = Back(i);
            return result;
        }
    }
    public (long down, long bytes) LastMinute(long now)
    {
        lock (sync)
        {
            long down = 0, bytes = 0;
            for (int j = 0; j < count; j++)
            {
                Sample s = Back(j);
                if (s.Time <= now - 60) break;
                if (s.Time > now - 59) down += s.ForeignBytes.Down;
                bytes += s.ForeignBytes.Total;
            }
            return (down, bytes);
        }
    }
    public Dictionary<long,long> Observed(long from,long till)
    {
        lock(sync)return coverage.Where(p=>p.Key>=from && p.Key<till).ToDictionary();
    }
    public long Active(long from, long till)
    {
        long active = 0;
        lock (sync)
            foreach (var x in coverage)
                if (x.Key >= from && x.Key < till) active += x.Value;
        return active;
    }
    public long Peak(long from, long till, int i)
    {
        lock (sync)
        {
            long max = 0;
            bool rolling = count > 0 && from >= Back(0).Time - 3600;
            if (!rolling || from < Back(count - 1).Time - 1)
                foreach (var (time, values) in peaks)
                    if (time >= from && time < till) max = Math.Max(max, values[i]);
            if (rolling)
                for (int j = 0; j < count; j++)
                {
                    var s = Back(j);
                    if (s.Time < from) break;
                    if (s.Time >= till) continue;
                    var v = s.Values;
                    long total = i < 4 ? v[i].Total : v[0].Total + v[1].Total + v[2].Total;
                    max = Math.Max(max, total);
                }
            return max;
        }
    }
}

sealed record Snapshot(long Time, Row[] Live, long Streak, long Session, Totals Totals, Timeline Line,
    long FastDown, long FastTotal, long Revision)
{
    public Row[] Intervals {get;init;}=[];
    public static Snapshot Empty => new(Now, [], 0, Now, Totals.Empty, new(new(), new()), 0, 0, 0);
    public Dictionary<long,long> Observed(long from,long till)
    {
        return Line.Observed(from,till);
    }
    public long Active(long from, long till) => Line.Active(from, till);
    public long Peak(long from, long till, int i = 4) => Line.Peak(from, till, i);
}
