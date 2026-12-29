namespace RTN;

static class Observation
{
    // Do not infer the order of individual missing seconds within a stored bucket.
    public static List<(long start, long end)> Gaps(Dictionary<long, long> coverage, long from, long until)
    {
        List<(long, long)> result = [];
        long cursor = from;
        long cutoff = Unix(DateTime.Today.AddDays(-8));
        cutoff -= cutoff % 3600;
        foreach (var (time, n) in coverage.OrderBy(x => x.Key))
        {
            if (n <= 0 || time >= until) continue;
            if (time > cursor) result.Add((cursor, time));
            cursor = Math.Max(cursor, time + (time < cutoff ? 3600 : 60));
        }
        if (cursor < until) result.Add((cursor, until));
        return result;
    }
}
