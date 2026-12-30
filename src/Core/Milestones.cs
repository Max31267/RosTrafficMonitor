namespace RTN;

static class Regions
{
    public static readonly string[] Union = "AM AZ BY EE GE KZ KG LV LT MD RU TJ TM UA UZ".Split();
    public static readonly string[] EU = "AT BE BG HR CY CZ DK EE FI FR DE GR HU IE IT LV LT LU MT NL PL PT RO SK SI ES SE".Split();
    public static readonly string[] Nato = "AL BE BG CA HR CZ DK EE FI FR DE GR HU IS IT LV LT LU ME NL MK NO PL PT RO SK SI ES SE TR GB US".Split();
    public static readonly string[] Warsaw = Union.Concat("AL BG CZ SK DE HU PL RO".Split()).ToArray();
    public static readonly Dictionary<string, string[]> Continents = new()
    {
        ["Африка"] = "DZ AO BJ BW BF BI CV CM CF TD KM CG CD CI DJ EG GQ ER SZ ET GA GM GH GN GW KE LS LR LY MG MW ML MR MU MA MZ NA NE NG RW ST SN SC SL SO ZA SS SD TZ TG TN UG ZM ZW".Split(),
        ["Азия"] = "AF AM AZ BH BD BT BN KH CN CY GE IN ID IR IQ IL JP JO KZ KW KG LA LB MY MV MN MM NP KP OM PK PH QA SA SG KR LK SY TJ TH TL TR TM AE UZ VN YE".Split(),
        ["Европа"] = "AL AD AT BY BE BA BG HR CZ DK EE FI FR DE GR HU IS IE IT LV LI LT LU MT MD MC ME NL MK NO PL PT RO RU SM RS SK SI ES SE CH UA GB".Split(),
        ["Северная Америка"] = "AG BS BB BZ CA CR CU DM DO SV GD GT HT HN JM MX NI PA KN LC VC TT US".Split(),
        ["Южная Америка"] = "AR BO BR CL CO EC GY PY PE SR UY VE".Split(),
        ["Австралия и Океания"] = "AU FJ KI MH FM NR NZ PW PG WS SB TO TV VU".Split(),
        ["Антарктида"] = ["AQ"]
    };
    public static readonly string[] UN = Continents.Values.SelectMany(x => x).Where(x => x != "AQ").Distinct().ToArray();
    public static readonly Dictionary<string, string[]> Extra = new()
    {
        ["Европа"] = "VA XK AX FO GG GI IM JE SJ".Split(),
        ["Азия"] = "HK MO TW PS".Split(),
        ["Африка"] = "RE YT EH SH IO".Split(),
        ["Северная Америка"] = "GL BM AI AW BQ CW KY MQ GP MS PM PR SX TC VG VI BL MF".Split(),
        ["Южная Америка"] = "GF FK".Split(),
        ["Австралия и Океания"] = "GU AS CK PF NC NU TK NF PN MP WF UM CX CC".Split(),
        ["Антарктида"] = "TF GS BV HM".Split()
    };
}

sealed record Milestones(Dictionary<string, Volume> Volume, HashSet<string> Today,
    bool Oil, bool Allies, bool Offline, bool Nato, bool Warsaw, int Parallel, long Silent, bool Balanced)
{
    public static Milestones Empty => new(new(), new(), false, false, false, false, false, 0, 0, false);
}

sealed class RewardTracker
{
    readonly Dictionary<string, Volume> totals = new();
    readonly Dictionary<DateTime, HashSet<string>> partners = new();
    Dictionary<string, Volume> snapshot = new();
    HashSet<string> current = new();
    bool dirty, oil, allies, offline, nato, warsaw, balanced;
    int parallel;
    long silent;
    DateTime date;
    public void Carry(RewardTracker old) { silent = old.silent; parallel = old.parallel; balanced |= old.balanced; }
    public void Add(Row row)
    {
        if (row.Cat >= 2 || row.V.Total == 0) return;
        var key = row.K.Country;
        totals[key] = totals.GetValueOrDefault(key) + row.V;
        if (!partners.TryGetValue(row.At.Date, out var codes)) partners[row.At.Date] = codes = new();
        codes.Add(key);
        dirty = true;
    }
    public void CloseDays(DateTime today, Dictionary<DateTime, DayTotals> days, Dictionary<DateTime, long> observed)
    {
        foreach (var (day, seconds) in observed)
            if (day < today && seconds == Unix(day.AddDays(1)) - Unix(day) && days.GetValueOrDefault(day).Web.Total == 0)
                offline = true;
        foreach (var (day, codes) in partners)
        {
            if (day >= today) continue;
            var dayData = days[day];
            bool full = observed.GetValueOrDefault(day) == Unix(day.AddDays(1)) - Unix(day);
            if (full && dayData.Unknown.Total == 0)
            {
                oil |= dayData.Abroad.Up > dayData.Abroad.Down;
                allies |= codes.Count == 2 && codes.Contains("RU") && codes.Contains("BY");
            }
            nato |= Regions.Nato.All(codes.Contains);
            warsaw |= Regions.Warsaw.All(codes.Contains);
            balanced |= Half(dayData);
        }
    }
    static bool Half(DayTotals d) => d.Ru.Total + d.Abroad.Total >= 1_000_000_000 && Math.Round(d.Index ?? 0, 2) == 50;
    public void Tick(Row[] rows, DayTotals day, long streak, bool internet, double elapsed)
    {
        if (elapsed <= 1.5 && rows.Length >= 20)
            parallel = Math.Max(parallel, rows.Where(r => r.Cat < 2 && r.V.Down > 0).Select(r => r.K.Country).Distinct().Count());
        silent = internet || streak == 0 ? 0 : Math.Min(streak, silent + 1);
        balanced |= Half(day);
    }
    public Milestones Get(DateTime today)
    {
        if (dirty || date != today)
        {
            snapshot = new(totals);
            current = partners.TryGetValue(today, out var codes) ? new(codes) : new();
            date = today; dirty = false;
        }
        return new(snapshot, current, oil, allies, offline, nato, warsaw, parallel, silent, balanced);
    }
}

static class NewAwards
{
    public static void Append(List<Goal> goals, Dashboard vm, Options o)
    {
        var t = vm.S.Totals;
        var m = t.Milestones;
        Volume Country(string code) => m.Volume.GetValueOrDefault(code);
        var money = vm.Billing.Paid;
        void G(int id, int rarity, string title, string text, double value, double target = 1, string[]? missing = null)
            => goals.Add(new Goal(id, title, text, value, target, rarity) { Missing = missing });
        void Set(int id, int rarity, string title, string text, string[] codes, bool daily = false, bool complete = false)
        {
            var absent = complete ? Array.Empty<string>() : codes.Where(c => daily ? !m.Today.Contains(c) : !m.Volume.ContainsKey(c)).ToArray();
            G(id, rarity, title, text, codes.Length - absent.Length, codes.Length, absent);
        }
        G(35, 0, "Иностранный агент", "Отправить первый пакет в Украину", Country("UA").Up > 0 ? 1 : 0);
        G(36, 0, "Англичанка гадит", "Получить 1 ГБ из Великобритании", Country("GB").Down / 1e9);
        G(37, 0, "Братские народы", "Отправить 1 ГБ в Беларусь", Country("BY").Up / 1e9);
        G(38, 0, "Перевёрнутый пакет", "Получить первый пакет из Австралии", Country("AU").Down > 0 ? 1 : 0);
        G(39, 0, "Государство в долгу не останется", "Накопить первую копейку", money >= .01m ? 1 : 0);
        G(40, 0, "Нефтяная игла", "За полные сутки отдать за рубеж больше, чем получить", m.Oil ? 1 : 0);
        G(41, 1, "Нейтралитет", "Обменяться 1 ГБ со Швейцарией", Country("CH").Total / 1e9);
        G(42, 1, "Социальный рейтинг +100", "Получить 10 ГБ из Китая", Country("CN").Down / 1e9, 10);
        G(43, 1, "Возвращение Орды", "Получить первый пакет из Монголии", Country("MN").Down > 0 ? 1 : 0);
        G(44, 1, "Параллельный импорт", "Получать данные из 20 стран в одну секунду", m.Parallel, 20);
        G(45, 1, "Двойное гражданство", "Доля РФ 50,00% за день при известном объёме от 1 ГБ", m.Balanced ? 1 : 0);
        G(46, 1, "Свидетель Роскомнадзора", "24 часа наблюдения без интернет-трафика", m.Offline ? 86400 : m.Silent, 86400);
        G(47, 2, "Госдеп финансирует", "Получить 100 ГБ из США", Country("US").Down / 1e9, 100);
        G(48, 2, "Утечка мозгов", "Отправить 100 ГБ за рубеж", t.All.Abroad.Up / 1e9, 100);
        G(49, 2, "Отрицательный рост", "Израсходовать 10 лимитов за расчётный период", (double)vm.Billing.MaxCycle, (double)o.Limit * 10);
        G(50, 2, "Дефолт 1998", "Накопить ровно 1 998,00 ₽ с точностью до копейки", vm.Billing.Hit1998 ? 1 : 0);
        G(51, 2, "Союзное государство", "Полные сутки обмениваться только с РФ и Беларусью, с обеими странами", m.Allies ? 1 : 0);
        G(52, 2, "1984", "Провести 1984 часа под наблюдением", t.Active / 3600d, 1984);
        G(53, 3, "А она точно не американская?", "Получить первый пакет из Гренландии", Country("GL").Down > 0 ? 1 : 0);
        G(54, 3, "Божественное соединение", "Получить первый пакет из Ватикана", Country("VA").Down > 0 ? 1 : 0);
        Set(55, 3, "Развал СССР", "Обменяться данными со всеми 15 бывшими республиками СССР", Regions.Union);
        Set(56, 3, "Окно в Европу", "Обменяться данными со всеми странами ЕС", Regions.EU);
        G(57, 3, "Национальный проект", "Накопить 1 млн ₽", (double)money, 1e6);
        G(58, 4, "Пингвин на связи", "Получить первый пакет из Антарктиды", Country("AQ").Down > 0 ? 1 : 0);
        Set(59, 4, "Статья 5", "Все страны НАТО за календарные сутки", Regions.Nato, true, m.Nato);
        Set(60, 4, "Варшавский договор", "Все страны-преемники участников за календарные сутки", Regions.Warsaw, true, m.Warsaw);
        G(61, 4, "Минус квартира", "Накопить 5 млн ₽", (double)money, 5e6);
        var missing = Regions.Continents.Where(p => !p.Value.Concat(Regions.Extra[p.Key]).Any(c => Country(c).Down > 0)).Select(p => p.Key).ToArray();
        G(62, 4, "Собирание земель", "Получить трафик со всех семи континентов", 7 - missing.Length, 7, missing);
        G(63, 5, "Невозможное возможно", "Обменяться первым пакетом с КНДР", Country("KP").Total > 0 ? 1 : 0);
        Set(64, 5, "ООН", "Обменяться трафиком со всеми государствами — членами ООН", Regions.UN);
        G(65, 5, "Абсолютный суверенитет", "30 полных активных суток подряд только с РФ", t.Run, 30);
        G(66, 3, "Мэн в чёрном", "Получить первый пакет с острова Мэн", Country("IM").Down>0?1:0);
    }
}
