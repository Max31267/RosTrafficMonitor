namespace RTN;

// Only the publisher mutates this book. UI reads immutable summaries.
readonly record struct DayTotals(Volume Ru, Volume Abroad, Volume Unknown, Volume Lan)
{
    public Volume Web => Ru + Abroad + Unknown;
    public Volume this[int i] => i switch { 0 => Ru, 1 => Abroad, 2 => Unknown, _ => Lan };
    public double? Index => Ru.Total + Abroad.Total == 0 ? null : Stats.Share(Ru.Total, Ru.Total + Abroad.Total);
    public DayTotals Add(int category, Volume v) => category switch
    {
        0 => this with { Ru = Ru + v },
        1 => this with { Abroad = Abroad + v },
        2 => this with { Unknown = Unknown + v },
        _ => this with { Lan = Lan + v }
    };

    public Row[] Rows(long t) => [new(new(t,"RU",""), Ru), new(new(t,"XX",""), Abroad),
        new(new(t,"??",""), Unknown), new(new(t,"LAN",""), Lan)];
}

sealed record Totals(DayTotals Today, DayTotals All, Volume Week, long Covered, long Active,
    long Night, int Apps, int Days, Dictionary<string, long> Countries,
    double BestIndex, bool LowIndex, bool Perfect, int Run,
    KeyValuePair<DateTime, DayTotals>[] Past, Volume BeforeSession)
{
    public Dictionary<DateTime,long> PastCoverage {get;init;}=new();
    public long TodayCoverage {get;init;}
    public Dictionary<string,long> DailyApps {get;init;}=new();
    public Milestones Milestones {get;init;}=Milestones.Empty;
    public static readonly Totals Empty = new(default, default, default, 0, 0, 0, 0, 0, new(), 0, false, false, 0, [], default);
}

// Historical daily totals change on rollover, not on every UI tick.
sealed class CounterBook
{
    public readonly RewardTracker Rewards=new();
    public DayTotals Today(long t)=>days.GetValueOrDefault(Local(t).Date);
    readonly Dictionary<DateTime, DayTotals> days = new();
    readonly Dictionary<string, long> countries = new();
    readonly HashSet<string> apps = new();
    readonly SortedDictionary<long, Volume> week = new();
    readonly Queue<long> observation = new();
    readonly Dictionary<long, long> coverage;
    Dictionary<DateTime,long> pastCoverage=new();
    readonly Dictionary<DateTime, long> observedDays = new();
    DayTotals all;
    Volume rolling;
    long covered, active, night;
    int onlineDays;
    DateTime date;
    double bestIndex;
    bool low, perfect, calendarDirty = true, countriesDirty = true;
    int bestRun;
    Dictionary<string, long> publishedCountries = new();
    KeyValuePair<DateTime, DayTotals>[] past = [];
    readonly Volume beforeSession;
    readonly DateTime sessionDate;
    DateTime appDay;
    readonly Dictionary<string,long> dailyApps=new();
    Dictionary<string,long> publishedApps=new();
    static readonly Dictionary<string,long> EmptyApps=new();
    bool appsDirty;
    void CountApp(Row row)
    {
        if(row.Cat!=1 || row.At.Date<appDay)return;
        if(row.At.Date!=appDay){dailyApps.Clear();appDay=row.At.Date;}
        dailyApps[row.K.App]=dailyApps.GetValueOrDefault(row.K.App)+row.V.Total;
        appsDirty=true;
    }
    public CounterBook(Store store, long now, long session, Volume? before = null)
    {
        date = Local(now).Date;
        sessionDate = Local(session).Date;
        foreach(var row in store.Read(Unix(date),slice:Slice.Pairs))CountApp(row);
        coverage = store.Coverage();
        foreach (var (time, seconds) in coverage.OrderBy(x => x.Key))
        {
            var day = Local(time).Date;
            active += seconds;
            observedDays[day] = observedDays.GetValueOrDefault(day) + seconds;
            if (time < now - 604800) continue;
            observation.Enqueue(time);
            covered += seconds;
        }
        foreach (var r in store.Read(slice: Slice.Countries)) Add(r, false);
        foreach (var app in store.KnownApps()) apps.Add(app);
        foreach (var r in store.Read(now - 604800, slice: Slice.Week)) AddWeek(r);
        beforeSession = before ?? days.GetValueOrDefault(sessionDate).Abroad;
    }

    void AddWeek(Row r)
    {
        week[r.K.T] = week.GetValueOrDefault(r.K.T) + r.V;
        rolling += r.V;
    }

    public void Add(Row row, bool live = true)
    {
        if(live)CountApp(row);
        Rewards.Add(row);
        var at = row.At;
        int cat = row.Cat;
        DayTotals previous = days.GetValueOrDefault(at.Date);
        if (previous.Web.Total == 0 && cat != 3) onlineDays++;
        days[at.Date] = previous.Add(cat, row.V);
        all = all.Add(cat, row.V);
        if (at.Date != date) calendarDirty = true;
        if (cat == 3) return;
        if (at.Hour < 6) night += row.V.Total;
        if (apps.Count < 10 && row.K.App.Length != 0) apps.Add(row.K.App);
        if (cat < 2)
        {
            countries[row.K.Country] = countries.GetValueOrDefault(row.K.Country) + row.V.Total;
            countriesDirty = true;
        }
        if (cat == 1 && live) AddWeek(row);
    }

    public long Observe(long time)
    {
        var day = Local(time).Date;
        var old = coverage.GetValueOrDefault(time);
        if (old >= 60) return old;
        if (old == 0) observation.Enqueue(time);
        covered++;
        active++;
        if (day != date) calendarDirty = true;
        observedDays[day] = observedDays.GetValueOrDefault(day) + 1;
        return coverage[time] = old + 1;
    }

    void RecalculateCalendar()
    {
        pastCoverage=new(observedDays);
        past = days.Where(x => x.Key < date && x.Value.Web.Total > 0).OrderBy(x => x.Key).ToArray();
        bestRun = 0;
        bestIndex = 0;
        low = perfect = false;
        int run = 0;
        DateTime prev = default;
        foreach (var (day, v) in past)
        {
            if (v.Ru.Total + v.Abroad.Total >= 1_000_000_000)
            {
                bestIndex = Math.Max(bestIndex, v.Index ?? 0);
                low |= v.Index < 1;
            }
            bool clean = v.Web == v.Ru && observedDays.GetValueOrDefault(day) == Unix(day.AddDays(1)) - Unix(day);
            perfect |= clean && v.Ru.Total >= 1_000_000_000;
            run = clean ? (prev == day.AddDays(-1) ? run + 1 : 1) : 0;
            bestRun = Math.Max(bestRun, run);
            prev = day;
        }
        Rewards.CloseDays(date,days,observedDays);
        calendarDirty = false;
    }

    public Totals Get(long time)
    {
        long cutoff = time - 604800;
        while (week.Count != 0)
        {
            var first = week.First();
            if (first.Key >= cutoff) break;
            rolling = new(rolling.Down - first.Value.Down, rolling.Up - first.Value.Up);
            week.Remove(first.Key);
        }
        while (observation.TryPeek(out long min) && min < cutoff)
            covered -= coverage[observation.Dequeue()];
        DateTime day = Local(time).Date;
        if (date != day || calendarDirty)
        {
            date = day;
            RecalculateCalendar();
        }
        if (countriesDirty)
        {
            publishedCountries = new(countries);
            countriesDirty = false;
        }
        if(appsDirty){publishedApps=new(dailyApps);appsDirty=false;}
        return new(days.GetValueOrDefault(date), all, rolling, covered, active, night, apps.Count, onlineDays,
            publishedCountries, bestIndex, low, perfect, bestRun, past, beforeSession){
                Milestones=Rewards.Get(date),
                TodayCoverage=observedDays.GetValueOrDefault(date),
                PastCoverage=pastCoverage,
                DailyApps=appDay==date?publishedApps:EmptyApps};
    }

    public Dictionary<long, long> Coverage => coverage;
}

// Rebuild historical cycle charges only on a date or tariff change.
sealed class TariffService
{
    KeyValuePair<DateTime, DayTotals>[]? saved;
    (decimal, decimal, bool, bool, bool, int) tariff;
    readonly List<(DateTime day, decimal charge)> charges = new();
    decimal previous, cycleBefore, previousBest;
    public decimal MaxCycle {get;private set;}
    public bool Hit1998 {get;private set;}
    public decimal Paid { get; private set; }
    public decimal Biggest { get; private set; }
    public decimal FirstDay { get; private set; }
    public bool Exact { get; private set; }
    public decimal Used { get; private set; }
    public DateTime Start { get; private set; }
    public DateTime End { get; private set; }

    public void Update(Options o, Totals totals, DateTime now)
    {
        var key = (o.Price, o.Limit, o.InOnly, o.Round, o.AllPaid, o.Day);
        DateTime start = o.Start(now);
        if (saved != totals.Past || key != tariff || start != Start)
        {
            Start = start;
            End = o.Start(now, 1);
            saved = totals.Past;
            tariff = key;
            charges.Clear();
            MaxCycle=0;Hit1998=false;
            previous = previousBest = cycleBefore = FirstDay = 0;
            Exact = false;
            DateTime period = default;
            foreach (var (day, v) in saved)
            {
                DateTime cycle = o.Start(day);
                if (period != cycle)
                {
                    if (period < Start && cycleBefore >= o.Limit * .99m && cycleBefore <= o.Limit) Exact = true;
                    period = cycle;
                    cycleBefore = 0;
                }
                decimal amount = o.Gb(v.Abroad);
                if (day == Start) FirstDay = amount;
                decimal cost = o.Charge(cycleBefore + amount) - o.Charge(cycleBefore);
                previousBest = Math.Max(previousBest, cost);
                previous += cost;
                Hit1998|=decimal.Round(previous,2)==1998;
                MaxCycle=Math.Max(MaxCycle,cycleBefore+amount);
                charges.Add((day, cost));
                cycleBefore += amount;
            }
            if (period != Start)
            {
                if (cycleBefore >= o.Limit * .99m && cycleBefore <= o.Limit) Exact = true;
                cycleBefore = 0;
            }
        }
        decimal today = o.Gb(totals.Today.Abroad);
        Used = cycleBefore + today;
        if (now.Date == Start) FirstDay = today;
        var delta = o.Charge(Used) - o.Charge(cycleBefore);
        Paid = previous + delta;
        MaxCycle=Math.Max(MaxCycle,Used);
        Hit1998|=decimal.Round(Paid,2)==1998;
        Biggest = Math.Max(previousBest, delta);
    }

    // Only session / rolling hour can begin inside a day. Deduct pre-window
    // usage before applying rounding and the free tier for that cycle.
    public decimal Cost(Options o, Snapshot s, long from, long until, Volume? selected = null)
    {
        if (until <= from) return 0;
        if (from == 0 && until > s.Time) return Paid;
        DateTime today = Local(s.Time).Date;
        DateTime first = from == 0 ? DateTime.MinValue : Local(from);
        DateTime last = Local(until - 1).Date;
        decimal total = last >= today && first.Date <= today ? Paid - previous : 0;
        foreach (var (day, cost) in charges)
            if (day >= first.Date && day <= last) total += cost;
        if (first.TimeOfDay == TimeSpan.Zero) return total;
        var cycle = o.Start(first);
        Volume prior = default, included = default;
        foreach (var (day, v) in s.Totals.Past)
        {
            if (day >= cycle && day < first.Date) prior += v.Abroad;
            if (day >= first.Date && day <= last) included += v.Abroad;
        }
        if (last >= today) included += s.Totals.Today.Abroad;
        decimal before = from == s.Session ? o.Gb(s.Totals.BeforeSession)
            : Math.Max(0, o.Gb(included) - o.Gb(selected ?? default));
        return total - (o.Charge(o.Gb(prior) + before) - o.Charge(o.Gb(prior)));
    }
}
