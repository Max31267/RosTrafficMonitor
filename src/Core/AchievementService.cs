namespace RTN;

record Goal(int Id, string Name, string Detail, double Value, double Target, int Rarity) { public string[]? Missing { get; init; } }

static class AchievementService
{
    public static List<Goal> Goals(Dashboard vm, Options o)
    {
        var goals = new List<Goal>();
        void G(string title, string detail, double value, double target = 1, int rarity = 0) => goals.Add(new(goals.Count, title, detail, value, target, rarity));
        var facts = vm.S.Totals;
        var volume = facts.All.Abroad;
        var countries = facts.Countries;
        var europe = "AT AL AD BE BA BG BY HR CY CZ DK EE FO FI FR DE GI GR GG HU IS IE IM IT JE LV LI LT LU MT MD MC ME NL MK NO PL PT RO SM RS SK SI ES SE CH UA GB VA XK".Split();
        decimal costs = vm.Billing.Paid, biggest = vm.Billing.Biggest;
        long active = facts.Active;
        double gb = volume.Total / 1e9;
        G(L("Rewards177"), L("Rewards178"), gb * 1000);
        G(L("Rewards179"), L("Rewards180"), europe.Sum(c => countries.GetValueOrDefault(c)) / 1e9, 1, 1);
        foreach (var (country, name) in new[]
        {
            ("NL", L("Rewards181")),
            ("DE", L("Rewards182")),
            ("US", L("Rewards183")),
            ("CN", L("Rewards184"))
        }

        )
            G(name, L("Rewards185") + Country(country), countries.GetValueOrDefault(country) / 1e9, 10, 2);
        G(L("Rewards186"), L("Rewards187"), countries.Count, 50, 2);
        G(L("Rewards188"), L("Rewards189"), countries.Count, 100, 3);
        G(L("Rewards190"), L("Rewards191"), vm.S.FastDown / 1e9, 1, 3);
        G(L("Rewards192"), L("Rewards193"), vm.Used > o.Limit ? 1 : 0);
        foreach (var (value, title) in new[]
        {
            (1000, L("Rewards194")),
            (10000, L("Rewards195")),
            (100000, L("Rewards196"))
        }

        )
            G(title, L("Rewards197") + value + " ₽", (double)costs, value, value == 1000 ? 2 : 4);
        G(L("Rewards198"), L("Rewards199"), gb, 1000, 3);
        G(L("Rewards200"), L("Rewards201"), gb, 10000, 4);
        G(L("Rewards202"), L("Rewards203"), facts.BestIndex, 90, 1);
        G(L("Rewards204"), L("Rewards205"), facts.BestIndex, 99, 2);
        G(L("Rewards206"), L("Rewards207"), facts.Perfect ? 1 : 0, 1, 4);
        G(L("Rewards208"), L("Rewards209"), facts.Run, 7, 4);
        G(L("Rewards210"), L("Rewards211"), facts.LowIndex ? 1 : 0, 1, 5);
        G(L("Rewards212"), L("Rewards213"), (double)vm.Billing.FirstDay, (double)o.Limit, 3);
        G(L("Rewards214"), L("Rewards215"), vm.Billing.Exact ? 1 : 0, 1, 5);
        G(L("Rewards216"), L("Rewards217"), vm.S.Streak, 86400, 2);
        G(L("Rewards218"), L("Rewards219"), active / 3600d, 1000, 4);
        G(L("Rewards220"), L("Rewards221"), (double)biggest, (double)o.Budget, 3);
        G(L("Rewards222"), L("Rewards223"), facts.All.Web.Total / 1e6);
        G(L("Rewards224"), L("Rewards225"), facts.All.Lan.Total / 1e6, 100, 1);
        G(L("Rewards226"), L("Rewards227"), active, 3600);
        G(L("Rewards228"), L("Rewards229"), facts.Night / 1e9, 1, 2);
        G(L("Rewards230"), L("Rewards231"), facts.All.Web.Up / 1e9, 5, 1);
        G(L("Rewards232"), L("Rewards233"), facts.All.Web.Down / 1e9, 100, 2);
        G(L("Rewards234"), L("Rewards235"), facts.Apps, 10, 1);
        G(L("Rewards236"), L("Rewards237"), facts.Days, 30, 3);
        G(L("Rewards238"), L("Rewards239"), countries.GetValueOrDefault("JP") / 1e9, 1, 2);
        G(L("Rewards240"), L("Rewards241"), countries.GetValueOrDefault("KZ") / 1e9, 1, 1);
        NewAwards.Append(goals, vm, o);
        return goals;
    }

}

sealed record NotificationProgress(bool First,int Activity,string Partner);

sealed class NotificationService
{
    (long, long, long, DateTime, KeyValuePair<DateTime, DayTotals>[]?, decimal, decimal, decimal, decimal) lastEval;
    public readonly Bureau Office=new();
    string currentCycle = "";
    public int? AwardLevel { get; private set; }
    public void RestoreHistory(Dashboard vm, Options o, Journal state)
    {
        int added = 0;
        foreach (var goal in AchievementService.Goals(vm, o))
            if (goal.Id >= 35 && goal.Value >= goal.Target && state.Won.TryAdd(goal.Id, DateTime.Now)) added++;
        if (added == 0) return;
        state.History.Insert(0, DateTime.Now.ToString("g") + "   ·   Начислено наград по истории: " + added);
        state.History = state.History.Take(200).ToList();
        state.Save();
    }
    internal NotificationProgress Progress
    {
        get=>new(first,activity,partner);
        set=>(first,activity,partner)=(value.First,value.Activity,value.Partner);
    }
    bool first = true;
    int activity;
    string partner = "";
    public void Evaluate(Dashboard vm, Options o, Journal state, Action<string> Notice, bool full)
    {
        string Joke(string a, string b) => o.Level >= 2 ? a : b;
        if (first)
        {
            first = false;
            if (o.Events)
                Notice(Joke(L("Rewards242"), L("Rewards243")));
        }

        string cycle = vm.Start.ToString("yyyyMMdd");
        if (cycle != currentCycle)
        {
            currentCycle = cycle;
            state.Notices.RemoveWhere(key => !key.StartsWith(cycle, StringComparison.Ordinal));
        }
        void Once(string key, string msg)
        {
            if (state.Notices.Add(cycle + key))
                Notice(msg);
        }

        if (o.Alerts)
        {
            foreach(var (app,cap) in o.DailyCaps)
                if(cap>0 && vm.S.Totals.DailyApps.GetValueOrDefault(app)/1e9m>=cap)
                    Once($"app:{Local(vm.S.Time):yyyyMMdd}:{app}",$"{app} • достигнут дневной лимит зарубежного трафика {cap} ГБ");
            foreach (var s in o.Thresholds.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                decimal n = decimal.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0;
                if (n is < 1 or > 10000) continue;
                if (vm.Percent >= n)
                    Once("p" + n, o.Level >= 2 ? n switch
                    {
                        50 => L("Rewards244"),
                        90 => L("Rewards245"),
                        100 => L("Rewards246"),
                        _ => L("Rewards247", n)
                    } : L("Rewards247", n));
            }

            if (vm.Used >= o.Limit + 100)
                Once("100gb", Joke(L("Rewards248"), L("Rewards249")));
        }

        if (o.Sounds && vm.Cost >= o.Bell && !o.Quiet && !full && state.Notices.Add(cycle + "sound" + Math.Floor(vm.Cost / o.Bell)))
        {
            if (o.SoundKind == 0) Chime.Play();
            else System.Media.SystemSounds.Asterisk.Play();
            state.Save();
        }

        if (o.Events && o.Level == 2 && vm.S.Totals.Today.Web.Total >= 1000000000)
        {
            string key = "daily" + DateTime.Today.ToString("yyyyMMdd");
            int countries = vm.S.Totals.Milestones.Today.Count;
            Once(key, o.Level == 3 ? $"Получено донесение от {countries} зарубежных и отечественных узлов связи. Гигабайт приобщён к делу." : $"Цифровая дипломатия: за сегодня на связи {countries} стран.");
            if (o.Level == 3 && countries >= 20) Once(key + "20", "Потребовалось расширить штат цифрового посольства.");
        }
        if (o.Events)
        {
            if (vm.S.FastTotal >= 500e6)
                Once("fast" + DateTime.Today.ToString("yyyyMMdd"), Joke(L("Rewards250"), L("Rewards251")));
            if (vm.S.Totals.Today.Web.Total >= 1e9 && vm.S.Totals.Today.Index >= 95)
                Once("local", Joke(L("Rewards252"), L("Rewards253")));
            var top = vm.S.Live.Where(r => r.Cat == 1).DefaultIfEmpty().MaxBy(r => r.V.Total).K.Country ?? "";
            activity = top == partner && top != "" ? activity + 1 : 0;
            partner = top;
            if (activity >= 300)
                Once("long", Joke(L("Rewards254"), L("Rewards255")));
        }

        if (vm.S.FastDown >= 1000000000 && state.Won.TryAdd(8, DateTime.Now))
        {
            state.Save();
            if (o.Medals)
            { AwardLevel = 3; try { Notice(L("Rewards190")); } finally { AwardLevel = null; } }
        }

        if(o.Level>=2 && o.Events)
        {
            try{Office.Evaluate(vm,o,Notice);}
            catch(Exception e) when(e is IOException or UnauthorizedAccessException or FormatException)
            {
                Lexicon.Error="Сатира · "+e.GetType().Name;
            }
        }
        // Traffic, time milestones and tariff changes are the only inputs.
        var stamp = (vm.S.Revision, vm.S.Totals.Milestones.Silent / 86400 + vm.S.Streak / 86400, vm.S.Totals.Active / 3600, vm.Start,
            vm.S.Totals.Past, o.Limit, o.Budget, vm.Billing.Paid, vm.Used);
        if (stamp == lastEval) return;
        lastEval = stamp;
        foreach (var g in AchievementService.Goals(vm, o))
            if (g.Value >= g.Target && state.Won.TryAdd(g.Id, DateTime.Now))
            {
                state.Save();
                if (o.Medals)
                {
                    AwardLevel = g.Rarity;
                    try { Notice(L("Rewards256") + (o.Humor ? g.Name : "№ " + (g.Id + 1)) + "»"); }
                    finally { AwardLevel = null; }
                }

            }
    }

}
