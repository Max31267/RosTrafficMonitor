namespace RTN;

// Only immutable, closed intervals are cached. Live rows are merged on every read.
sealed class PeriodCache
{
    readonly Dictionary<object, (object data, long size, long used)> items = new();
    long stamp, limit;
    public long Bytes { get; private set; }
    public int Count => items.Count;
    public long Hits { get; private set; }
    public void Configure(Options o)
    {
        limit = o.DataCache ? Math.Clamp(o.CacheMB, 8, 1024) * 1048576L : 0;
        Trim(0);
    }
    void Trim(long room)
    {
        while (Bytes + room > limit && items.Count > 0)
        {
            var least = items.MinBy(x => x.Value.used);
            Bytes -= least.Value.size;
            items.Remove(least.Key);
        }
    }
    public void Clear() { items.Clear(); Bytes = Hits = 0; }
    public PeriodData? Find(Request key)=>Lookup<PeriodData>(key);
    public T? Lookup<T>(object key) where T:class
    {
        if (!items.TryGetValue(key, out var entry)) return null;
        items[key] = (entry.data, entry.size, ++stamp);
        Hits++;
        return (T)entry.data;
    }
    public void Keep(Request key, PeriodData value)
    {
        if (limit == 0 || items.ContainsKey(key)) return;
        long cost = 768;
        foreach (var rows in new[] { value.Rows, value.Chart })
            foreach (var r in rows) cost += 112L + 2L * (r.K.Country.Length + r.K.App.Length);
        foreach (var k in value.Rates.Keys) cost += 128 + 2L * k.Length;
        Put(key,value,cost);
    }
    public void Replace(object key,object value,long cost)
    {
        if(items.Remove(key,out var old))Bytes-=old.size;
        Put(key,value,cost);
    }
    public void Put(object key,object value,long cost)
    {
        if (cost > limit || items.ContainsKey(key)) return;
        Trim(cost);
        items.Add(key, (value, cost, ++stamp));
        Bytes += cost;
    }
}
