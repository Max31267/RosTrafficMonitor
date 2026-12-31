using System.Text.Json.Serialization;
namespace RTN;

sealed record Finding(DateTime When, string Title, string Message, string Evidence, int Rarity);
sealed class StoryProgress
{
    public DateTime Last { get; set; }
    public int Stages { get; set; }
    public long Down { get; set; }
    public long Up { get; set; }
    public HashSet<string> Places { get; set; } = [];
}

// The file contains known profile IDs and aggregated counters only. No raw
// process names, endpoints, hostnames or packet contents are serialized.
sealed class BureauState
{
    public Dictionary<string, StoryProgress> Stories { get; set; } = new();
    public Dictionary<string, Finding> Archive { get; set; } = new();
    public Dictionary<string, long> Cooldown { get; set; } = new();
    public HashSet<string> Tried { get; set; } = [];
    public Dictionary<string, DateTime> Contacts { get; set; } = new();
    public List<string> Reports { get; set; } = [];
    public HashSet<string> DailyCountries { get; set; } = [];
    public string Top { get; set; } = "—";
    public DateTime Day { get; set; }
    public long LastBanner { get; set; }
    public long LastStory { get; set; }
    public string LastOffice { get; set; } = "";
    public string LastLine { get; set; } = "";
    public void Save() => Atomic(FileAt("bureau.json"), this);
    public bool Allow(string id, long now, int days)
    {
        if (Cooldown.GetValueOrDefault(id) > now) return false;
        if (Cooldown.Count >= 1000) Cooldown.Remove(Cooldown.MinBy(x => x.Value).Key);
        Cooldown[id] = now + days * 86400L;
        return true;
    }
}

sealed class Bureau
{
    public static readonly string[] Ranks = ["Обычная", "Необычная", "Редкая", "Эпическая", "Легендарная", "Абсурдная"];
    public static int Rarity(int roll) => roll switch { < 600 => 0, < 850 => 1, < 950 => 2, < 990 => 3, < 999 => 4, _ => 5 };
    public static int SecretCount => Lexicon.Countries.Value.Keys.Count(x => x.Length == 2 && x != "RU") + Extra.Length;
    static readonly string[] Extra = ["Внутренняя проверка","Коррупционный скандал","Холодная война","Международный саммит",
        "Вторжение пингвинов","Божественное вмешательство","Великий змеиный заговор","Дипломатический абсурд",
        "Географический парадокс","Слишком много свободного времени","Информационный вакуум","404 — суверенитет не найден",
        "Указ № 666","Парадокс наблюдателя","Ровно по плану","Антарктическая экспедиция","Святая троица",
        "Шведский стол","Импортозамещение наоборот","Американский патриот","Третья мировая","Бюрократическая сингулярность",
        "Экономический коллапс","Искусственный интеллект захватил власть","Ошибка 200","Железный занавес",
        "Экономическое чудо","Дипломатический кризис","Внезапное импортозамещение","Государственный переворот","Налог на налог","Сам себе враг"];
    BureauState? memory;
    public void Reset() { memory = new(); Flush(); }
    public BureauState State => memory ??= Load<BureauState>("bureau.json");
    readonly Random random;
    public Bureau(Random? source = null) => random = source ?? Random.Shared;
    public string? Error { get; private set; }
    public void Flush()
    {
        if (memory == null) return;
        try { memory.Save(); Error = null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Error = "Архив сатиры · " + e.GetType().Name; }
    }
    long lastTime, checkpoint, high100, high300, high500, high1000, idle;
    readonly Queue<(long time, decimal cost, double? share)> recent = new();
    readonly Dictionary<string, (long down, long up)> daily = new();
    readonly Queue<(long time, string code, long bytes)> geo = new();
    readonly Queue<long> switches = new();
    readonly Queue<(long time, decimal cost)> costs = new();
    string? leader;
    long nextCombination;
    bool lastUpdate;
    public bool DeliverBanner { get; private set; }
    public string Preview(Options o, int index)
    {
        if (o.Level < 2) return o.Level == 0 ? "Мониторинг активен" : "Пакет принят к рассмотрению.";
        var q = Lexicon.Lines("privacy");
        string title = o.Level == 3 && o.Jokes.Agencies ? Lexicon.Lines("offices")[index % Lexicon.Lines("offices").Length] + "\n" : "";
        return title + (o.Jokes.Self && index % 2 == 0 ? q[(index / 2) % q.Length] :
            Lexicon.Story("python", index % 10) + " " + Lexicon.Lines("closing")[index % 12]);
    }

    public static string Summary(DateTime day, DayTotals v, int countries, string top)
    {
        var index = v.Index;
        string verdict = index switch
        {
            null => "Комиссии не хватило доказательств.",
            < 10 => "Импортозамещение признано декоративным.",
            < 40 => "Поставщики прислали благодарственное письмо.",
            < 60 => "Баланс сил временно устраивает обе бухгалтерии.",
            < 90 => "Суверенитет растёт быстрее сметы.",
            _ => "Таможенники просят работы."
        };
        return $"{day:dd.MM.yyyy}  ·  {v.Web.Total / 1e9:N2} ГБ  ·  РФ {v.Ru.Total / 1e9:N2} ГБ  ·  за рубежом {v.Abroad.Total / 1e9:N2} ГБ\n" +
            $"Индекс: {Dashboard.Pct(index)}  ·  {countries} {Lexicon.Form(countries, "страна", "страны", "стран")}  ·  лидер наблюдения: {top}\n" + verdict;
    }

    static readonly Dictionary<string, List<(string id, string[] apps, string text)>> Pairs = BuildPairs();
    static Dictionary<string, List<(string, string[], string)>> BuildPairs()
    {
        var map = new Dictionary<string, List<(string, string[], string)>>();
        foreach (var (id, text) in Lexicon.Combinations.Value.OrderByDescending(x => x.Key.Count(c => c == '+')))
        {
            var names = id.Split('+');
            if (!map.TryGetValue(names[0], out var list)) map[names[0]] = list = [];
            list.Add((id, names, text));
        }
        return map;
    }

    public void Evaluate(Dashboard vm, Options o, Action<string> notice)
    {
        var now = vm.S.Time;
        if (o.Level < 2 || !o.Events || now <= lastTime) return;
        var date = Local(now);
        bool strict = o.Level == 3;
        var cfg = o.Jokes;
        var state = State;
        var all = vm.S.Totals;
        var today = all.Today;
        bool save = false;
        if (state.Day != date.Date)
        {
            if (strict && cfg.Daily && state.Day != default)
            {
                var old = all.Past.FirstOrDefault(x => x.Key == state.Day);
                if (old.Value.Web.Total > 0)
                {
                    state.Reports.Insert(0, Summary(old.Key, old.Value, state.DailyCountries.Count, state.Top));
                    if (state.Reports.Count > 31) state.Reports.RemoveAt(31);
                }
            }
            recent.Clear(); costs.Clear(); geo.Clear(); switches.Clear(); leader = null;
            state.Day = date.Date;
            state.Tried.Clear();
            state.DailyCountries.Clear();
            state.Top = "—";
            daily.Clear();
            save = true;
        }
        if (now - lastTime > 2)
        {
            high100 = high300 = high500 = high1000 = idle = 0;
            recent.Clear(); costs.Clear(); geo.Clear(); switches.Clear(); leader = null;
        }
        lastTime = now;
        if (!strict || !cfg.Secrets) { recent.Clear(); costs.Clear(); geo.Clear(); switches.Clear(); leader = null; }
        var active = new HashSet<string>();
        var places = new HashSet<string>();
        var events = new List<(string key, string text, int priority)>();
        void Event(string key, string text, int priority)
        {
            if (!state.Tried.Contains(key)) events.Add((key, text, priority));
        }
        void Discovery(string id, string name, string text, string evidence, int min = 0)
        {
            if (!strict || !cfg.Secrets || state.Archive.ContainsKey(id) || !state.Tried.Add("secret:" + id)) return;
            save = true;
            int roll = Rarity(random.Next(1000));
            if (roll < min) return;
            state.Archive[id] = new(date, name, text, evidence, roll);
            Event("case:" + id, name + ". " + text + " " + evidence, 100 + roll);
        }
        void Secret(int i, bool condition, string text, string facts, int min = 0)
        {
            if (condition) Discovery("case-" + i, Extra[i], text, facts, min);
        }

        long allRate = vm.Rate.Total, abroad = vm.Speed[1].Total;
        bool night = date.Hour < 6;
        foreach (var r in vm.S.Intervals)
        {
            if (r.Cat == 3 || r.V.Total == 0) continue;
            string cc = r.K.Country;
            if (r.Cat < 2)
            {
                places.Add(cc); state.DailyCountries.Add(cc);
                if (strict && cfg.Secrets) { if (geo.Count >= 16384) geo.Dequeue(); geo.Enqueue((now, cc, r.V.Total)); }
                if (cfg.Countries && state.Contacts.TryGetValue(cc, out var previous) && previous < date.Date.AddDays(-30))
                    Event("return:" + cc, "Восстановлены дипломатические отношения. Страна: " + Dashboard.Country(cc) + ".", 78);
                state.Contacts[cc] = date.Date;
            }
            var id = Lexicon.Id(r.K.App);
            if (id == null || id == "rostrafficmonitor" && !cfg.Self) continue;
            active.Add(id);
            if (!cfg.Apps) continue;
            var pair = daily.GetValueOrDefault(id);
            daily[id] = (pair.down + r.V.Down, pair.up + r.V.Up);
            if (!state.Stories.TryGetValue(id, out var story)) state.Stories[id] = story = new();
            bool returned = story.Last != default && story.Last <= date.Date.AddDays(-7);
            story.Last = date.Date;
            story.Down += r.V.Down;
            story.Up += r.V.Up;
            if (r.Cat < 2) story.Places.Add(cc);
            int stage = returned ? 9 : story.Places.Count >= 20 ? 8 : night && story.Down + story.Up >= 1e6 ? 7 :
                story.Up >= 1e8 ? 6 : story.Down >= 1e11 ? 4 : story.Down >= 5e9 ? 3 : story.Down >= 1e9 ? 2 :
                story.Up >= 1e6 ? 5 : r.Cat == 1 ? 1 : 0;
            int[] candidates = [stage, 4, 3, 2, 6, 5, 1, 0];
            foreach (int n in candidates)
            {
                if (n < 5 && n < stage && stage < 5) continue;
                if ((story.Stages & (1 << n)) != 0) continue;
                if (n != stage && !(n == 0 || n == 1 && r.Cat == 1 || n == 2 && story.Down >= 1e9 || n == 3 && story.Down >= 5e9 || n == 4 && story.Down >= 1e11 || n == 5 && story.Up >= 1e6 || n == 6 && story.Up >= 1e8)) continue;
                Event($"story:{id}:{n}", $"{id} · {Lexicon.Story(id, n)}", n == 0 ? 25 : n == 1 ? 32 : 75 + n);
                break;
            }
            if (id == "python" && cfg.Countries && r.Cat == 1)
            {
                var direction = Lexicon.Lines("directions").FirstOrDefault(d => d.StartsWith(cc + " "));
                if (direction != null) Event("python:" + cc, $"Python · {Dashboard.Country(cc)} · {"↓ " + vm.Size(r.V.Down) + " ↑ " + vm.Size(r.V.Up)}. " + direction[3..], 94);
            }
            // Each geographical case has a local time window, direction and minimum burst.
            int seed = Lexicon.Hash(cc);
            long amount = seed % 2 == 0 ? r.V.Down : r.V.Up;
            if (strict && cfg.Secrets && cfg.Countries && r.Cat == 1 && date.Hour / 4 == seed % 6 &&
                amount >= 10000 * (1 + seed % 31) && Lexicon.Countries.Value.TryGetValue(cc, out var local))
                Discovery("geo-" + cc, "Особый маршрут · " + Dashboard.Country(cc), local + ". " + Lexicon.Profiles[id].Lines[0] + ".",
                    $"{id} · {(seed % 2 == 0 ? "↓" : "↑")} {vm.Size(amount)} · {date:HH:mm}", 2);
        }

        if (strict && active.Count > 1 && cfg.Apps && now >= nextCombination)
        {
            nextCombination = now + 5;
            foreach (var id in active)
                if (Pairs.TryGetValue(id, out var rules))
                    foreach (var rule in rules)
                        if (rule.apps.All(active.Contains))
                            Event("combo:" + rule.id, rule.id.Replace("+", " + ") + ". " + rule.text, rule.apps.Length > 2 ? 98 : 88);
        }
        if (daily.Count > 0) state.Top = daily.MaxBy(x => x.Value.down + x.Value.up).Key;
        if (strict && cfg.Secrets)
        {
            while (geo.TryPeek(out var x) && now - x.time >= 60) geo.Dequeue();
            while (recent.TryPeek(out var y) && now - y.time > 3600) recent.Dequeue();
            var old = recent.FirstOrDefault();
            while (costs.TryPeek(out var oldest) && oldest.time < now - 60) costs.Dequeue();
            var minute = costs.Count > 0 && costs.Peek().time == now - 60 ? costs.Peek() : default;
            costs.Enqueue((now, vm.Cost));
            recent.Enqueue((now, vm.Cost, today.Index));
            var top = vm.S.Live.Where(x => x.Cat < 2).GroupBy(x => x.K.Country).MaxBy(g => g.Sum(r => r.V.Total))?.Key;
            if (top != null && top != leader) { if (leader != null) switches.Enqueue(now); leader = top; }
            while (switches.TryPeek(out long switchAt) && now - switchAt > 3600) switches.Dequeue();
            bool self = active.Contains("rostrafficmonitor") && cfg.Self;
            long own = vm.S.Live.Where(x => x.Cat != 3 && Lexicon.Id(x.K.App) == "rostrafficmonitor").SumV().Total;
            long outSelf = vm.S.Live.Where(x => x.Cat == 1 && Lexicon.Id(x.K.App) == "rostrafficmonitor").SumV().Total;
            string count = places.Count + " стран за интервал.";
            Secret(0, self && outSelf > 0, "Ведомство вызвало само себя для дачи объяснений.", vm.SpeedText(outSelf));
            Secret(1, self && outSelf > 1e6 && outSelf > own * .9, "Проверкой руководит проверяемый.", "Более 90% за рубежом.");
            Secret(2, places.Contains("US") && places.Contains("RU"), "Пакеты с двух сторон встретились в одной очереди.", "Россия и США.");
            Secret(3, places.Count >= 30, "Переводчики просят перерыв.", count);
            Secret(4, places.Contains("AQ"), "С юга прислали лёд для сервера.", "Антарктида.");
            Secret(5, places.Contains("VA"), "Ответ пришёл с благословением.", "Ватикан.");
            Secret(6, date.Hour == 3 && vm.S.Live.Where(r => r.Cat < 2 && Lexicon.Id(r.K.App) == "python").Select(r => r.K.Country).Distinct().Count() >= 5, "Пять террариумов синхронизировали часы.", "Python · 03:00–04:00.");
            Secret(7, places.IsSupersetOf(["US", "KP", "RU"]), "Протокол встречи никто не подписал.", "США, КНДР и Россия.");
            if (places.Count > 0 && now % 5 == 0)
            {
                var ten = geo.Where(x => x.time > now - 10).Select(x => x.code).ToHashSet();
                Secret(8, Regions.Continents.Values.Count(c => c.Any(ten.Contains)) >= 6, "Глобус попросил передышку.", "Шесть континентов за 10 секунд.");
                Secret(14, geo.GroupBy(x => x.code).MaxBy(g => g.Sum(x => x.bytes))?.Key == "AQ", "Начальник экспедиции носит фрак.", "Антарктида лидирует за минуту.");
                Secret(15, new[] { "VA", "IT", "CH" }.All(c => geo.Any(x => x.code == c)), "Благословение, паста и нейтралитет.", "Три страны за минуту.");
            }
            idle = allRate == 0 ? idle + 1 : 0;
            Secret(9, vm.S.Streak >= 604800, "Рекомендуется ознакомиться с понятием «улица».", "168 часов наблюдения.");
            Secret(10, idle >= 3600, "Комиссия заслушала тишину.", "Час без трафика.");
            Secret(11, today.Abroad.Total >= 404e9 && today.Index < 1, "Суверенитет не найден.", "404 ГБ, индекс ниже 1%.");
            Secret(12, decimal.Round(vm.Cost, 2) == 666, "Бухгалтер попросил святой воды.", "666 ₽.");
            Secret(13, self && own == allRate && own > 0, "Мы наблюдаем, как мы наблюдаем.", "Единственный активный процесс — РТН.");
            Secret(16, new[] { "steam", "discord", "chrome" }.All(id => vm.S.Live.Any(x => x.K.Country == "SE" && Lexicon.Id(x.K.App) == id)), "Данные подаются без ограничений.", "Steam, Discord и Chrome в Швеции.");
            Secret(17, vm.S.Live.Any(x => Lexicon.Id(x.K.App) == "yandex" && x.Cat == 1 && x.V.Total > 1e6), "У отечественного обозревателя заграничный отпуск.", "Яндекс · более 1 МБ/с.");
            Secret(18, vm.S.Live.Any(x => Lexicon.Id(x.K.App) == "chrome" && x.Cat == 0 && x.V.Total > 1e6), "Зарубежный обозреватель перешёл на местное снабжение.", "Chrome · более 1 МБ/с из РФ.");
            Secret(19, places.Count >= 40, "Все страны требуют слова одновременно.", count);
            Secret(20, events.Count >= 5, "Канцелярия не успела описать саму себя.", events.Count + " поводов за один такт.");
            Secret(21, minute.time != 0 && vm.Cost - minute.cost > o.Budget, "Годовой отчёт пришлось перепечатать.", "Месячный бюджет за минуту.");
            long ai = daily.Where(x => Lexicon.Profiles[x.Key].Tag == "ai").Sum(x => x.Value.down + x.Value.up);
            Secret(22, ai > 5e9 && ai > today.Web.Total * .9, "Участие человека признано факультативным.", "ИИ занимает более 90% трафика.");
            Secret(23, allRate > 0 && date.Minute == 0, "Всё работает правильно. Ситуация признана подозрительной.", "Начало часа.", 5);
            Secret(24, all.Perfect, "Таможня весь день раскладывала пасьянс.", "Полные сутки только РФ.");
            if (all.Past.Length >= 2)
            {
                var a = all.Past[^2]; var b = all.Past[^1];
                Secret(25, a.Key.AddDays(1) == b.Key && a.Value.Abroad.Total > 1e9 && b.Value.Abroad.Total < a.Value.Abroad.Total * .1, "В бухгалтерии подозревают опечатку.", "Падение зарубежного объёма более чем на 90%.");
            }
            Secret(26, switches.Count >= 5, "Главный партнёр сменился в пятый раз.", "За последний час.");
            Secret(27, old.time != 0 && today.Index - old.share >= 50, "Индекс получил служебное повышение.", "+50 п.п. за час или быстрее.");
            Secret(28, old.time != 0 && old.share - today.Index >= 70, "Руководитель шкалы подал в отставку.", "−70 п.п. за час или быстрее.");
            bool downloading = ReleaseUpdates.Status.StartsWith("Загружаем", StringComparison.OrdinalIgnoreCase);
            Secret(29, cfg.Self && lastUpdate && vm.Cost > 0 && recent.Any(x => x.cost == 0), "РТН обнаружил новый источник дохода — себя.", "Во время обновления начались начисления.");
            lastUpdate = downloading;
            Secret(30, self && own > allRate * .5 && allRate > 1e6, "Расследование передали в соседний экземпляр.", "РТН занимает больше половины канала.");
            Secret(31, today.Web.Total > 10e9 && Math.Round(today.Index ?? 0, 2) == 50, "Весы приняли решение единогласно.", "50,00% при объёме более 10 ГБ.");
        }
        foreach (var line in Lexicon.Lines("traffic"))
        {
            var split = line.Split('|');
            if (split.Length == 2 && today.Abroad.Total >= long.Parse(split[0]))
                Event("volume:" + split[0], split[1] + " За день: " + vm.Size(today.Abroad.Total) + ".", 45 + split[0].Length);
        }
        foreach (var line in Lexicon.Lines("finance"))
        {
            var split = line.Split('|');
            if (split.Length == 2 && vm.Cost >= decimal.Parse(split[0], CultureInfo.GetCultureInfo("ru-RU")))
                Event("money:" + split[0], split[1] + " По квитанции РТН · " + vm.Cost.ToString("N2") + " ₽.", 50 + split[0].Length);
        }
        high100 = abroad > 12500000 ? high100 + 1 : 0;
        high300 = abroad > 37500000 ? high300 + 1 : 0;
        high500 = abroad > 62500000 ? high500 + 1 : 0;
        high1000 = abroad > 125000000 ? high1000 + 1 : 0;
        if (high100 >= 60) Event("speed100", "Зафиксировано минутное превышение скорости импорта.", 66);
        if (high300 >= 30) Event("speed300", "Таможня не успевает оформлять пакеты.", 68);
        if (high500 >= 10) Event("speed500", "Введён режим повышенной готовности.", 70);
        if (high1000 >= 5) Event("speed1000", "Граница пройдена на сверхзвуковой скорости.", 72);
        if (strict && night && today.Web.Total >= 1e9 && allRate > 0)
            Event("night", date.Hour switch { < 2 => "Рабочий день закончился. Ваше дело — нет.", < 4 => "Гражданин, вы вообще спите?", _ => "Ночная смена благодарит за занятость." }, 58);
        if (strict && cfg.Self && now - state.LastStory >= 3600)
            Event("privacy:" + date.DayOfYear % 20, Lexicon.Pick(Lexicon.Lines("privacy"), "case"), 40);

        if (now - state.LastStory >= 60 && events.Count > 0)
        {
            foreach (var candidate in events.OrderByDescending(x => x.priority))
            {
                state.Tried.Add(candidate.key);
                if (!state.Allow(candidate.key, now, candidate.priority >= 100 ? 90 : 14)) continue;
                if (candidate.key.StartsWith("money:") || candidate.key.StartsWith("volume:") || candidate.key.StartsWith("speed"))
                {
                    string prefix = candidate.key.Split(':')[0];
                    foreach (var item in events.Where(x => x.key.StartsWith(prefix, StringComparison.Ordinal))) state.Tried.Add(item.key);
                }
                if (candidate.key.StartsWith("story:"))
                {
                    var bits = candidate.key.Split(':');
                    int stage = int.Parse(bits[2]);
                    int mask = 1 << stage;
                    if (stage is >= 2 and <= 4) mask |= (1 << (stage + 1)) - 1;
                    if (stage == 6) mask |= 1 << 5;
                    state.Stories[bits[1]].Stages |= mask;
                }
                var offices = Lexicon.Lines("offices");
                string office = offices[random.Next(offices.Length)];
                if (office == state.LastOffice) office = offices[(Array.IndexOf(offices, office) + 1) % offices.Length];
                state.LastOffice = office;
                string result = "Сатира · " + (strict && cfg.Agencies ? office + " · " : "") + candidate.text;
                if (strict) result += " " + Lexicon.Lines("closing")[Lexicon.Mood(date) % Lexicon.Lines("closing").Length];
                if (state.LastLine == candidate.text) continue;
                state.LastLine = candidate.text;
                state.LastStory = now;
                DeliverBanner = cfg.Interval > 0 && now - state.LastBanner >= cfg.Interval * 60L && !o.Quiet;
                if (DeliverBanner) state.LastBanner = now;
                try { notice(result); } finally { DeliverBanner = false; }
                save = true;
                break;
            }
        }
        if (save || now - checkpoint >= 120) { checkpoint = now; Flush(); }
    }
}
