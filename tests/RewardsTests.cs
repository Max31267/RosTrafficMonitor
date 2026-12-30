namespace RTN;

static class RewardsTests
{
    internal static void Run(Action<bool, string> test)
    {
        test(Regions.UN.Length == 193 && Regions.Nato.Length == 32 && Regions.EU.Length == 27 && Regions.Union.Length == 15 && Regions.Warsaw.Length == 23, "membership sets");
        test(!Regions.UN.Contains("VA") && !Regions.UN.Contains("AQ") && Regions.UN.Contains("KP"), "UN exclusions");
        var sounds = Enumerable.Range(0, 6).Select(i => Chime.Wave(i, 55)).ToArray();
        test(sounds.All(w => w.Length > 44 && w.AsSpan(0, 4).SequenceEqual("RIFF"u8)) &&
            sounds.Select(w => Convert.ToBase64String(w)).Distinct().Count() == 6, "six distinct reward sounds");
        test(Chime.Wave(5, 0).Skip(44).All(b => b == 0), "muted reward");
        var opt = new Options { DataCache = true, CacheMB = 8, Quiet = true, Configured = false };
        var cache = new PeriodCache();
        cache.Configure(opt);
        var key = new Request(0, 100, Slice.Pairs, 0, 0, 0, 0, 0);
        var rows = Enumerable.Repeat(new Row(new(1, "RU", "test"), new(1, 1)), 32000).ToArray();
        var data = new PeriodData(rows, [], 0, new());
        cache.Keep(key, data); cache.Keep(key with { End = 101 }, data);
        test(cache.Find(key) == data && cache.Hits == 1, "cache hit");
        cache.Keep(key with { End = 102 }, data);
        test(cache.Find(key with { End = 101 }) == null && cache.Count == 2 && cache.Bytes <= 8 * 1048576, "LRU eviction");
        cache.Clear(); test(cache.Bytes == 0 && cache.Hits == 0, "clear cache");
        opt.DataCache = false; cache.Configure(opt); cache.Keep(key, data);
        test(cache.Count == 0, "cache disabled");
        Home = Path.Combine(Home, "awards"); Directory.CreateDirectory(Home);
        using var e = new Engine(opt);
        var vm = new Dashboard(e, opt);
        vm.RefreshLive();
        long t = Now;
        Row In(string code, long amount = 1) => new(new(t, code, "a"), new(amount, 0));
        var track = new RewardTracker();
        track.Add(In("UA"));
        track.Add(In("BY", 1000000000));
        List<Goal> Read()
        {
            vm.S = vm.S with { Totals = vm.S.Totals with { Milestones = track.Get(DateTime.Today) } };
            return AchievementService.Goals(vm, opt);
        }
        var goals = Read();
        test(goals.Count == 67 && goals.Select(x => x.Id).SequenceEqual(Enumerable.Range(0, 67)), "67 unique ordered IDs");
        test(goals.Skip(35).GroupBy(g => g.Rarity).Select(g => g.Count()).SequenceEqual(new[] { 6, 6, 6, 6, 5, 3 }), "rarity counts");
        test(goals[35].Value == 0 && goals[37].Value == 0, "direction is significant");
        track.Add(new(new(t, "UA", "a"), new(0, 1)));
        track.Add(new(new(t, "BY", "a"), new(0, 1000000000)));
        track.Add(In("IM")); test(Read()[66].Value==1,"Isle of Man incoming");
        track.Add(In("GL")); track.Add(In("VA")); track.Add(In("AQ"));
        foreach (var code in Regions.UN) track.Add(In(code, 100_000_000_000));
        var day = new DayTotals(new(500000000, 0), new(500000000, 0), default, default);
        track.Tick(Regions.Nato.Select(c => In(c)).ToArray(), day, 100, true, 1);
        goals = Read();
        test(new[] { 35, 36, 37, 38, 41, 42, 43, 44, 45, 47, 53, 54, 55, 56, 58, 59, 60, 62, 63, 64 }.All(id => goals[id].Value >= goals[id].Target), "direction, simultaneous traffic, sets and continents");
        test(goals[64].Missing?.Length == 0, "missing countries");
        var journal = new Journal();
        journal.Won[1] = DateTime.Today.AddYears(-1);
        var awards = new NotificationService();
        awards.RestoreHistory(vm, opt, journal);
        awards.RestoreHistory(vm, opt, journal);
        test(journal.Won[1] == DateTime.Today.AddYears(-1) && journal.Won.ContainsKey(64) && journal.History.Count == 1, "retroactive grant once and preserve dates");
        var d = DateTime.Today.AddDays(-1);
        var tracker = new RewardTracker();
        tracker.Add(new(new(Unix(d), "RU", ""), new(0, 400)));
        tracker.Add(new(new(Unix(d), "BY", ""), new(0, 400)));
        var daily = new Dictionary<DateTime, DayTotals> { [d] = new(new(0, 400), new(0, 400), default, default) };
        long duration = Unix(d.AddDays(1)) - Unix(d);
        tracker.CloseDays(DateTime.Today, daily, new() { [d] = duration - 1 });
        test(!tracker.Get(DateTime.Today).Allies, "no full-day award after gaps");
        tracker.CloseDays(DateTime.Today, daily, new() { [d] = duration });
        test(tracker.Get(DateTime.Today).Allies && tracker.Get(DateTime.Today).Oil, "complete RU/BY export day");
        var tariff = new Options { AllPaid = true, Price = 1998 };
        vm.Billing.Update(tariff, Totals.Empty with { Today = new(default, new(1000000000, 0), default, default) }, DateTime.Today);
        test(vm.Billing.Hit1998, "exact debt");
    }
}
