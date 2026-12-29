namespace RTN;

sealed class SatireOptions
{
    public bool Titles { get; set; } = true;
    public bool Apps { get; set; } = true;
    public bool Sites { get; set; } = true;
    public bool Countries { get; set; } = true;
    public bool Score { get; set; } = true;
    public bool Agencies { get; set; } = true;
    public bool Secrets { get; set; } = true;
    public bool Daily { get; set; } = true;
    public bool Self { get; set; } = true;
    public int Interval { get; set; } = 15; // 0 = journal only
}

sealed record Persona(string Tag, string[] Other, string[] Lines);
static class Lexicon
{
    static Dictionary<string, T> LoadFile<T>(string name)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "satire", name + ".json");
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, T>>(File.ReadAllText(path),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            Error = "Словарь сатиры недоступен: " + name;
            return new();
        }
    }
    public static string? Error;
    static readonly Lazy<Dictionary<string, Persona>> profiles = new(() => LoadFile<Persona>("apps"));
    public static Dictionary<string, Persona> Profiles => profiles.Value;
    static readonly Lazy<Dictionary<string, string>> aliases = new(() =>
    {
        var lookup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, p) in Profiles)
        {
            lookup[id] = id;
            foreach (string a in p.Other) lookup[a] = id;
        }
        return lookup;
    });
    public static string? Id(string key)
    {
        string stem = key.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? key[..^4] : key;
        if (stem.StartsWith("python3.", StringComparison.OrdinalIgnoreCase) && stem[8..].All(char.IsAsciiDigit)) stem = "python";
        return aliases.Value.GetValueOrDefault(stem);
    }
    public static readonly Lazy<Dictionary<string, string>> Countries = new(() => LoadFile<string>("countries"));
    public static readonly Lazy<Dictionary<string, string>> Combinations = new(() => LoadFile<string>("combinations"));
    public static readonly Lazy<Dictionary<string, string[]>> Stories = new(() => LoadFile<string[]>("stories"));
    static readonly Lazy<Dictionary<string, string[]>> phrases = new(() => LoadFile<string[]>("phrases"));
    static readonly Lazy<Dictionary<string, string>> services = new(() =>
    {
        var aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (title, words) in LoadFile<string[]>("services"))
        {
            aliases[title] = words[1];
            foreach (string domain in words[0].Split(',')) aliases[domain] = words[1];
        }
        return aliases;
    });
    public static string[] Lines(string group) => phrases.Value.GetValueOrDefault(group, ["РТН"]);
    public static int Hash(string key)
    {
        uint h = 0;
        foreach (char ch in key) h = unchecked(h * 31 + ch);
        return (int)(h & 0x7fffffff);
    }
    public static string Pick(string[] options, string key, int offset = 0)
        => options[(int)(((long)Hash(key) + DateTime.Today.Ticks / TimeSpan.TicksPerDay + offset) % options.Length)];
    public static int Mood(DateTime day) => day.Month == 1 && day.Day == 1 ? 11 :
        day.DayOfWeek == DayOfWeek.Friday ? 10 : Hash(day.ToString("yyyyMMdd")) % 10;
    public static string Privacy() => Pick(Lines("privacy"), "privacy");
    public static string CountryStatus(string key, Volume v, long total)
    {
        string text = Countries.Value.GetValueOrDefault(key, "Справка о гражданстве отсутствует");
        if (v.Total > total / 2 && total >= 10000000) text += " · главный партнёр";
        else if (v.Up > v.Down * 5 && v.Up >= 1000000) text += " · получатель помощи";
        else if (v.Total >= 1e9) text += " · оптовая партия";
        return text;
    }
    public static string Service(string key) => services.Value.GetValueOrDefault(key,
        key.Length == 0 ? "Показания засекречены" : Pick(Lines("small"), key));
    public static string Story(string id, int stage)
    {
        var p = Profiles[id];
        var lines = id == "python" ? Lines("python") : Stories.Value.GetValueOrDefault(p.Tag, ["Сведения поступили."]);
        return p.Lines[0] + ". " + lines[stage % lines.Length];
    }

    public static string Form(int number, string one, string few, string many)
        => number % 100 is 11 or 12 or 13 or 14 ? many : (number % 10) switch { 1 => one, 2 or 3 or 4 => few, _ => many };
}

readonly record struct Dossier(string Status, int? Score, string Explanation);
static class Assessment
{
    public static Dossier Describe(string key, Volume v, Volume foreign, long ru, int count, long night, long peak, Options o, string basic)
    {
        if (o.Level == 0 || !o.Jokes.Apps) return new("", null, "");
        if (o.Level == 1) return new(basic, null, basic);
        var id = Lexicon.Id(key);
        if (id == "rostrafficmonitor" && !o.Jokes.Self) return new("Служебное соединение", null, "Мониторинг");
        long unknown = v.Total - ru - foreign.Total;
        double share = Stats.Share(foreign.Total, foreign.Total + ru);
        int score = 0;
        var reasons = new List<string>();
        void Points(int n, string label) { if (n == 0) return; score += n; reasons.Add($"{n:+0;-0}   {label}"); }
        Points(share >= 95 ? 30 : share >= 75 ? 20 : share >= 50 ? 10 : share >= 25 ? 5 : 0, "Доля зарубежного трафика");
        Points(foreign.Total >= 1e11 ? 30 : foreign.Total >= 5e10 ? 20 : foreign.Total >= 1e10 ? 10 : foreign.Total >= 1e9 ? 5 : 0, "Объём импорта");
        Points(count > 50 ? 15 : count > 30 ? 10 : count > 10 ? 5 : 0, "Число стран");
        Points(night >= 1e9 ? 5 : 0, "Ночной обмен от 1 ГБ");
        Points(unknown > v.Total / 2 ? 10 : 0, "Без страны более половины");
        Points(foreign.Up > foreign.Down && foreign.Up >= 1e8 ? 10 : 0, "Преобладает отдача за рубеж");
        Points(peak > 62500000 ? 5 : 0, "Пик выше 500 Мбит/с");
        Points(v.Total == ru && ru >= 1e9 ? -20 : 0, "Только РФ");
        int? rating = o.Level == 3 && o.Jokes.Score && v.Total >= 1e7 ? Math.Clamp(score, 0, 100) : null;
        var extras = new List<string>();
        if (id == "python")
        {
            if (foreign.Up >= 1e8) extras.Add("Змея сливает данные. Серпентарий уведомлён");
            if (v.Down >= 1e9) extras.Add("Питон проглотил гигабайт");
            if (count >= 20) extras.Add("Змея расползлась по миру");
        }
        if (id == "rostrafficmonitor" && foreign.Total > 0) extras.Add("Ведомство само попало в реестр");
        if (id == "discord" && foreign.Total >= 1e9) extras.Add("Координатор массовых собраний");
        if (id == "steam" && v.Down >= 1e10) extras.Add("Котёл вышел на проектную мощность");
        if (foreign.Total >= 1e12) extras.Add("Открыт собственный таможенный терминал");
        if (foreign.Total >= 1e11) extras.Add("Системообразующий импортёр");
        if (peak > 62500000) extras.Add("Таможня не справляется");
        if (night >= 1e9) extras.Add("Работает под прикрытием");
        if (count > 50) extras.Add("Параллельное министерство иностранных дел");
        if (v.Total >= 1e9 && share is >= 49 and <= 51) extras.Add("Двойной агент");
        if (foreign.Up > foreign.Down * 2 && foreign.Up >= 1e8) extras.Add("Вывозит капитал");
        if (id != null)
        {
            var lines = Lexicon.Profiles[id].Lines;
            extras.Add(o.Level == 3 ? Lexicon.Pick(lines, key) : lines[0]);
            extras.AddRange(lines);
        }
        if (unknown > v.Total / 2) extras.Add("Документы в розыске");
        string group = key.Length == 0 ? "unknown" : ru == v.Total ? "local" : foreign.Total >= 1e9 ? "large" : "small";
        if (key.Length > 0 && id == null && extras.Count == 0 && v.Total > 0)
            extras.Add(Lexicon.Pick(Lexicon.Lines(group), key) + " · " + (v.Up > v.Down ? "экспорт" : "приём"));
        extras.Add(Lexicon.Pick(Lexicon.Lines(group), key));
        extras.Add(basic);
        string label = rating switch
        {
            null => " ",
            < 10 => "Благонадёжен",
            < 25 => "Вызывает вопросы",
            < 40 => "Под наблюдением",
            < 55 => "Требуется объяснительная",
            < 70 => "Иностранный агент",
            < 85 => "Особо опасен",
            < 100 => "Федеральный розыск",
            _ => "Личное дело передано наверх"
        };
        string description = string.Join("\n", extras.Where(x => x != "—").Distinct().Take(5));
        if (rating != null) description += "\n\nИгровая шкала · " + rating + "/100 · " + label + "\n" + string.Join("\n", reasons);
        return new(extras[0], rating, description);
    }
}
