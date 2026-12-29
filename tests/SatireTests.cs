namespace RTN;

static class SatireTests
{
    internal static void Run(Action<bool, string> check)
    {
        Home = Path.Combine(Home, "satire");
        Directory.CreateDirectory(Home);
        var o = new Options { Satire = 3, Quiet = true, Configured = false };
        check(Lexicon.Profiles.Count >= 300 && Lexicon.Countries.Value.Count == 254, "app and country profiles");
        check(Lexicon.Id("Python3.11.EXE") == "python" && Lexicon.Id("notpython.exe") == null, "exact aliases");
        check(Lexicon.Service("YouTube") == Lexicon.Service("youtube.com"), "service labels");
        check(Lexicon.Combinations.Value.Count >= 200 && Lexicon.Combinations.Value.Keys.All(k => k.Split('+').All(Lexicon.Profiles.ContainsKey)), "pair catalog");
        var lines = Lexicon.Profiles.Keys.SelectMany(id => Enumerable.Range(0, 10).Select(n => Lexicon.Story(id, n))).ToHashSet();
        check(lines.Count >= 3000 && Lexicon.Error == null, "generated stage variants");
        check(Lexicon.Lines("offices").Length == 40 && Lexicon.Lines("moods").Length == 12, "offices and moods");
        check(Lexicon.Form(21, "страна", "страны", "стран") == "страна" && Lexicon.Form(12, "страна", "страны", "стран") == "стран", "Russian counts");
        check(Enumerable.Range(0, 1000).GroupBy(Bureau.Rarity).Select(g => g.Count()).SequenceEqual(new[] { 600, 250, 100, 40, 9, 1 }), "rarity bands");
        var set = new[] { "Discord.exe", "Steam.exe", "python.exe", "comet.exe", "ChatGPT.exe", "Codex.exe" }.Select(k =>
            Assessment.Describe(k, new(50000000, 400), new(50000000, 400), 0, 1, 0, 0, o, "")).ToArray();
        check(set.Select(x => x.Status).Distinct().Count() == 6 && set.All(x => x.Score == 30), "distinct app verdicts and score");
        check(Assessment.Describe("steam.exe", new(1000, 0), new(1000, 0), 0, 1, 0, 0, o, "").Score == null, "insufficient sample");
        check(Assessment.Describe("x", new(0, 200000000000), new(0, 200000000000), 0, 60, 2000000000, 100000000, o, "").Score == 95, "score threshold bands");
        check(Lexicon.CountryStatus("SE", new(100, 0), 300) != Lexicon.CountryStatus("BZ", new(100, 0), 300), "country-specific satire");
        var brain = new Bureau(new Random(5));
        using var engine = new Engine(o);
        var vm = new Dashboard(engine, o);
        vm.RefreshLive();
        long t = Unix(DateTime.Today.AddHours(13).AddMinutes(22));
        var log = new List<string>();
        void Feed(params Row[] rows)
        {
            vm.S = vm.S with { Time = t, Intervals = rows, Live = rows };
            vm.Rate = rows.SumV();
            brain.Evaluate(vm, o, log.Add);
        }
        Row Traffic(string id, string cc) => new(new(t, cc, id + ".exe"), new(1000, 50));
        Feed(Traffic("python", "IN"));
        check(log.Count == 1 && log[0].Contains("заклинател"), "Python India");
        t += 61;
        Feed(Traffic("steam", "DE"), Traffic("discord", "DE"));
        check(log.Last().Contains("Рабочий день"), "paired activity");
        t += 61; Feed(Traffic("python", "AQ"));
        check(brain.State.Archive.Count == 1, "secret unlocked");
        t += 61; Feed(Traffic("python", "AQ"));
        check(brain.State.Archive.Count == 1, "no duplicate");
        t += 61; Feed();
        brain.Flush();
        var copy = Load<BureauState>("bureau.json");
        check(copy.Archive.Count == 1 && copy.Stories["python"].Down == 3000, "archive and story persistence");
        o.Humor = false; t += 100;
        int n = log.Count; Feed(Traffic("python", "US"));
        check(log.Count == n && brain.State.Stories["python"].Down == 3000, "neutral mode");
        check(!copy.Allow("python:IN", t, 14) && copy.Allow("python:IN", t + 15 * 86400, 14), "cooldown");
    }
}
