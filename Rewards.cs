namespace RTN;
sealed class Journal
{
    public Dictionary<int, DateTime> Won { get; set; } = new();
    public HashSet<string> Notices { get; set; } = [];
    public List<string> History { get; set; } = [];

    public void Save() => Atomic(FileAt("journal.json"), this);
}

record Goal(int Id, string Name, string Detail, double Value, double Target, int Rarity);
partial class Shell
{
    Journal state = Load<Journal>("journal.json");
    long lastNotice, lastEval;
    bool first = true;
    int activity;
    string partner = "";
    List<Goal> Goals()
    {
        var goals = new List<Goal>();
        void G(string title, string detail, double value, double target = 1, int rarity = 0) => goals.Add(new(goals.Count, title, detail, value, target, rarity));
        var web = vm.S.History.Web().ToArray();
        var f = vm.Foreign;
        var volume = f.SumV();
        var countries = web.Where(r => r.Cat < 2).GroupBy(r => r.K.Country).ToDictionary(g => g.Key, g => g.SumV().Total);
        var europe = "AT AL AD BE BA BG BY HR CY CZ DK EE FO FI FR DE GI GR GG HU IS IE IM IT JE LV LI LT LU MT MD MC ME NL MK NO PL PT RO SM RS SK SI ES SE CH UA GB VA XK".Split();
        var days = web.GroupBy(r => r.At.Date).OrderBy(g => g.Key).ToArray();
        var completed = days.Where(g => g.Key < DateTime.Today && g.Where(r => r.Cat < 2).SumV().Total >= 1e9).Select(g => g.Index()).ToArray();
        var costs = o.Cost(f, 0, vm.S.Time + 1);
        decimal running = 0, biggest = 0;
        DateTime period = default;
        foreach (var day in f.GroupBy(r => r.At.Date).OrderBy(g => g.Key))
        {
            var start = o.Start(day.Key);
            if (start != period)
            {
                period = start;
                running = 0;
            }

            decimal amount = o.Gb(day.SumV());
            biggest = Math.Max(biggest, o.Charge(running + amount) - o.Charge(running));
            running += amount;
        }

        var active = vm.S.Coverage.Values.Sum();
        double gb = volume.Total / 1e9;
        G(L("Rewards177"), L("Rewards178"), gb * 1000);
        G(L("Rewards179"), L("Rewards180"), europe.Sum(c => countries.GetValueOrDefault(c)) / 1e9, 1, 1);
        foreach (var(country, name)in new[]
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
        G(L("Rewards190"), L("Rewards191"), vm.S.Seconds.Where(s => s.Time > vm.S.Time - 59).Sum(s => s.Values[1].Down) / 1e9, 1, 3);
        G(L("Rewards192"), L("Rewards193"), vm.Used > o.Limit ? 1 : 0);
        foreach (var(value, title)in new[]
        {
            (1000, L("Rewards194")),
            (10000, L("Rewards195")),
            (100000, L("Rewards196"))
        }

        )
            G(title, L("Rewards197") + value + " ₽", (double)costs, value, value == 1000 ? 2 : 4);
        G(L("Rewards198"), L("Rewards199"), gb, 1000, 3);
        G(L("Rewards200"), L("Rewards201"), gb, 10000, 4);
        G(L("Rewards202"), L("Rewards203"), completed.Max() ?? 0, 90, 1);
        G(L("Rewards204"), L("Rewards205"), completed.Max() ?? 0, 99, 2);
        int run = 0, best = 0;
        bool perfect = false;
        DateTime? prev = null;
        foreach (var d in days.Where(d => d.Key < DateTime.Today))
        {
            long a = Unix(d.Key), b = Unix(d.Key.AddDays(1));
            bool clean = vm.S.Active(a, b) == b - a && d.All(r => r.Cat == 0);
            if (clean && d.SumV().Total >= 1e9)
                perfect = true;
            run = clean ? (prev == d.Key.AddDays(-1) ? run + 1 : 1) : 0;
            prev = d.Key;
            best = Math.Max(best, run);
        }

        G(L("Rewards206"), L("Rewards207"), perfect ? 1 : 0, 1, 4);
        G(L("Rewards208"), L("Rewards209"), best, 7, 4);
        G(L("Rewards210"), L("Rewards211"), completed.Any(n => n < 1) ? 1 : 0, 1, 5);
        G(L("Rewards212"), L("Rewards213"), (double)o.Gb(f.Between(Unix(vm.Start), Unix(vm.Start.AddDays(1))).SumV()), (double)o.Limit, 3);
        G(L("Rewards214"), L("Rewards215"), f.GroupBy(r => o.Start(r.At)).Any(g => g.Key < vm.Start && o.Gb(g.SumV()) / o.Limit is >= .99m and <= 1m) ? 1 : 0, 1, 5);
        G(L("Rewards216"), L("Rewards217"), vm.S.Streak, 86400, 2);
        G(L("Rewards218"), L("Rewards219"), active / 3600d, 1000, 4);
        G(L("Rewards220"), L("Rewards221"), (double)biggest, (double)o.Budget, 3);
        G(L("Rewards222"), L("Rewards223"), web.SumV().Total / 1e6);
        G(L("Rewards224"), L("Rewards225"), vm.S.History.Where(r => r.Cat == 3).SumV().Total / 1e6, 100, 1);
        G(L("Rewards226"), L("Rewards227"), active, 3600);
        G(L("Rewards228"), L("Rewards229"), web.Where(r => r.At.Hour < 6).SumV().Total / 1e9, 1, 2);
        G(L("Rewards230"), L("Rewards231"), web.SumV().Up / 1e9, 5, 1);
        G(L("Rewards232"), L("Rewards233"), web.SumV().Down / 1e9, 100, 2);
        G(L("Rewards234"), L("Rewards235"), web.Select(r => r.K.App).Where(s => s != "").Distinct().Count(), 10, 1);
        G(L("Rewards236"), L("Rewards237"), days.Length, 30, 3);
        G(L("Rewards238"), L("Rewards239"), countries.GetValueOrDefault("JP") / 1e9, 1, 2);
        G(L("Rewards240"), L("Rewards241"), countries.GetValueOrDefault("KZ") / 1e9, 1, 1);
        return goals;
    }

    void Notice(string text)
    {
        state.History.Insert(0, DateTime.Now.ToString("g") + "   ·   " + text);
        state.History = state.History.Take(200).ToList();
        state.Save();
        if (o.Quiet || Full() || Now - lastNotice < 60)
            return;
        lastNotice = Now;
        tray.ShowBalloonTip(4500, L("Desktop95"), text, Forms.ToolTipIcon.None);
    }

    void Evaluate()
    {
        if (!engine.Net.Active)
            return;
        string Joke(string a, string b) => o.Humor ? a : b;
        if (first)
        {
            first = false;
            if (o.Events)
                Notice(Joke(L("Rewards242"), L("Rewards243")));
        }

        string cycle = vm.Start.ToString("yyyyMMdd");
        void Once(string key, string msg)
        {
            if (state.Notices.Add(cycle + key))
                Notice(msg);
        }

        if (o.Alerts)
        {
            foreach (var s in o.Thresholds.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                decimal n = Number(s, 1, 10000);
                if (vm.Percent >= n)
                    Once("p" + n, o.Humor ? n switch
                    {
                        50 => L("Rewards244"),
                        90 => L("Rewards245"),
                        100 => L("Rewards246"),
                        _ => L("Rewards247", n)} : L("Rewards247", n));
            }

            if (vm.Used >= o.Limit + 100)
                Once("100gb", Joke(L("Rewards248"), L("Rewards249")));
        }

        if (o.Sounds && vm.Cost >= o.Bell && !o.Quiet && !Full() && state.Notices.Add(cycle + "sound" + Math.Floor(vm.Cost / o.Bell)))
        {
            if (o.SoundKind == 0) Chime.Play();
            else System.Media.SystemSounds.Asterisk.Play();
            state.Save();
        }

        if (o.Events)
        {
            if (vm.S.Seconds.TakeLast(60).Sum(s => s.Values[1].Total) >= 500e6)
                Once("fast" + DateTime.Today.ToString("yyyyMMdd"), Joke(L("Rewards250"), L("Rewards251")));
            if (vm.Total.Total >= 1e9 && vm.Web.Index() >= 95)
                Once("local", Joke(L("Rewards252"), L("Rewards253")));
            var top = vm.S.Live.Where(r => r.Cat == 1).DefaultIfEmpty().MaxBy(r => r.V.Total).K.Country ?? "";
            activity = top == partner && top != "" ? activity + 1 : 0;
            partner = top;
            if (activity >= 300)
                Once("long", Joke(L("Rewards254"), L("Rewards255")));
        }

        if (vm.S.Seconds.TakeLast(59).Sum(s => s.Values[1].Down) >= 1000000000 && state.Won.TryAdd(8, DateTime.Now))
        {
            state.Save();
            if (o.Medals && o.Humor)
                Notice(L("Rewards190"));
        }

        if (Now - lastEval < 10)
            return;
        lastEval = Now;
        foreach (var g in Goals())
            if (g.Value >= g.Target && state.Won.TryAdd(g.Id, DateTime.Now))
            {
                state.Save();
                if (o.Medals && o.Humor)
                    Notice(L("Rewards256") + g.Name + "»");
                if (page == 7 && IsVisible)
                    Go(7);
            }
    }

    void Awards()
    {
        var grid = new System.Windows.Controls.Primitives.UniformGrid
        {
            Columns = 2
        };
        foreach (var g in Goals().OrderByDescending(g=>state.Won.ContainsKey(g.Id)).ThenByDescending(g=>g.Value/g.Target))
        {
            bool won = state.Won.TryGetValue(g.Id, out var date);
            var icon = Text(char.ConvertFromUtf32(new[] { 0xe701, 0xe774, 0xe80f, 0xe713, 0xe735, 0xe909, 0xe707, 0xe708, 0xe916, 0xe8c7, 0xe8c8, 0xe8c9, 0xe7bf, 0xe753, 0xe7c3, 0xe73e, 0xe8fb, 0xe72e, 0xe7ba, 0xe7c9, 0xe706, 0xe9d2, 0xe823, 0xe81c, 0xe825, 0xe768, 0xe839, 0xe917, 0xe708 + 1, 0xe898, 0xe896, 0xe71d, 0xe8b7, 0xe706 + 5, 0xe716 }[g.Id]), 26, won ? Accent : Muted);
            icon.FontFamily = new("Segoe MDL2 Assets");
            var card = Card(Line(icon, Text(o.Humor ? g.Name : "№ " + (g.Id + 1), 16, Ink, true)), Text(g.Detail), Bar(() => won ? 100 : 100 * g.Value / g.Target, colors[0]), Text(new[] { L("Rewards257"), L("Rewards258"), L("Rewards259"), L("Rewards260"), L("Rewards261"), L("Rewards262") }[g.Rarity] + "  ·  " + (won ? date.ToString("g") : Pct(100 * g.Value / g.Target)), 12, Muted));
            card.Background=won?PanelBrush:Brushes.Transparent;
            card.BorderThickness=new Thickness(0,0,0,1);
            card.CornerRadius=new CornerRadius(0);
            if(won)Fade(card);
            grid.Children.Add(card);
        }

        Add(Ends(Text(L("Achievements"),17,Ink,true),Text($"{state.Won.Count} / 35",23,Accent,true)),
            Bar(()=>100d*state.Won.Count/35,colors[0]),grid);
    }

    void Messages()
    {
        Add(Split(Card(Text(L("Options"),17,Ink,true),Divider(),Flag(L("Rewards263"), o.Quiet, v => o.Quiet = v), Flag(L("Rewards264"), o.Alerts, v => o.Alerts = v), Flag(L("Rewards265"), o.Medals, v => o.Medals = v), Flag(L("Rewards266"), o.Events, v => o.Events = v), Flag(L("Rewards267"), o.Sounds, v => o.Sounds = v), Pick([L("Cash"),L("SystemSound")],o.SoundKind,i=>{o.SoundKind=i;o.Save();}),Text(L("Rewards268"), 13, Muted)), Card(Text(L("Alerts"),17,Ink,true),Divider(),Live(() => string.Join("\n\n", state.History.DefaultIfEmpty(L("Rewards269"))))),.85));
    }
}

