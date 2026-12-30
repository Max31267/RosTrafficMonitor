namespace RTN;
readonly record struct Volume(long Down, long Up)
{
    public Volume PerSecond(double elapsed) => elapsed > 0
        ? new((long)Math.Round(Down / elapsed), (long)Math.Round(Up / elapsed)) : default;
    public long Total => Down + Up;

    public long Select(int dir) => dir == 1 ? Down : dir == 2 ? Up : Total;
    public static Volume operator +(Volume a, Volume b) => new(a.Down + b.Down, a.Up + b.Up);
}

readonly record struct Key(long T, string Country, string App);
readonly record struct Row(Key K, Volume V)
{
    public int Cat => K.Country switch
    {
        "RU" => 0,
        "??" => 2,
        "LAN" => 3,
        _ => 1
    };
    public DateTime At => Local(K.T);
}

static class Stats
{
    public static Volume SumV(this IEnumerable<Row> rows) => rows.Aggregate(default(Volume), (a, r) => a + r.V);
    public static double Share(long a, long total) => total == 0 ? 0 : 100d * a / total;
    public static double? Index(this IEnumerable<Row> rows)
    {
        long ru = 0, foreign = 0;
        foreach (var r in rows)
            if (r.Cat == 0)
                ru += r.V.Total;
            else if (r.Cat == 1)
                foreign += r.V.Total;
        return ru + foreign == 0 ? null : Share(ru, ru + foreign);
    }

    public static IEnumerable<Row> Web(this IEnumerable<Row> rows) => rows.Where(r => r.Cat < 3);
    public static IEnumerable<Row> Between(this IEnumerable<Row> rows, long start, long end) => rows.Where(r => r.K.T >= start && r.K.T < end);
}

sealed record Look(bool Light,bool Windows,string Color,int[] Order,int[] Hidden,bool Compact);
sealed class Options
{
    public Dictionary<string,Rate> Profiles {get;set;}=new();
    public Dictionary<DateTime,Rate> Contracts {get;set;}=new();
    public int? AccountDay {get;set;}
    public Dictionary<string,decimal> DailyCaps {get;set;}=new();
    public List<MiniPanel> Panels {get;set;}=[];
    public bool WindowsTheme {get;set;}
    public string Highlight {get;set;}="";
    public List<int> Blocks {get;set;}=[0,1,2,3,4];
    public HashSet<int> Hidden {get;set;}=[];
    public Dictionary<string,Look> Looks {get;set;}=new();
    public Dictionary<string,string> Groups {get;set;}=new();
    // Keep the 0.15.0 JSON key. It controls recording, never the active filter.
    [System.Text.Json.Serialization.JsonPropertyName("MonthlySites")]
    public bool RecordSites {get;set;}
    public bool RecordTraffic {get;set;}=true;
    public int SiteKeep {get;set;}
    public DateTime? RangeStart {get;set;}
    public DateTime? RangeEnd {get;set;}
    public Dictionary<DateTime,long> ArchiveSizes {get;set;}=new();
    public int OpenPeriod {get;set;}=5;
    public bool Offline {get;set;}
    CancellationTokenSource network=new();
    [System.Text.Json.Serialization.JsonIgnore]
    public CancellationToken OnlineToken => Offline ? new CancellationToken(true) : network.Token;
    public void SetOffline(bool value)
    {
        if(value){Offline=true;network.Cancel();}
        else {network=new();Offline=false;}
    }
    public bool AutoUpdate { get; set; } = true;
    public Dictionary<string,TableFilter> Tables { get; set; } = new();
    public bool Compact { get; set; }
    public bool Flags { get; set; } = true;
    public bool RailIcons { get; set; }
    public bool DataCache {get;set;}
    public int CacheMB {get;set;}=128;
    public SatireOptions Jokes {get;set;}=new();
    public int Satire {get;set;}=2;
    public int Level=>Humor?Math.Clamp(Satire,1,3):0;
    public bool AwardSound {get;set;}
    public int VolumePercent {get;set;}=45;
    public int Corner {get;set;}=3;
    public int BannerMonitor {get;set;}
    public HashSet<int> Tracking {get;set;}=[];
    public bool Humor { get; set; } = true;
    public bool Light { get; set; }
    public bool Binary { get; set; }
    public bool Bits { get; set; } = true;
    public bool Configured { get; set; }
    public bool AutoGeo { get; set; }
    public string[] Ids { get; set; } = [];
    public int Keep { get; set; } = 365;
    public decimal Limit { get; set; } = 50;
    public decimal Price { get; set; } = 150;
    public decimal Budget { get; set; } = 1000;
    public decimal Video { get; set; } = 5;
    public decimal Bell { get; set; } = 100;
    public string Thresholds { get; set; } = "50 75 90 100";
    public int Day { get; set; } = 1;
    public bool InOnly { get; set; }
    public bool Round { get; set; }
    public bool AllPaid { get; set; }
    public bool Quiet { get; set; }
    public bool Sounds { get; set; }
    public bool Alerts { get; set; } = true;
    public bool Medals { get; set; } = true;
    public bool Events { get; set; } = true;
    public bool Top { get; set; } = true;
    public bool Fixed { get; set; }
    public bool Pass { get; set; }
    public bool HideGame { get; set; }
    public int Widget { get; set; } = 1;
    public double Opacity { get; set; } = .9;
    public double Zoom { get; set; } = 1;
    public int Shortcut { get; set; }
    public int SoundKind { get; set; }
    public int Monitor { get; set; }
    public Dictionary<string, double[]> Positions { get; set; } = new();
    public string Tint { get; set; } = "#52E3BD";
    public double MapZoom {get;set;}=1;
    public double MapX {get;set;}
    public double MapY {get;set;}
    public bool Arcs { get; set; } = true;
    public double Lat { get; set; } = 56.01;
    public double Lon { get; set; } = 92.87;

    public DateTime Start(DateTime t, int shift = 0)
    {
        DateTime first = new(t.Year, t.Month, 1);
        DateTime At(int n)
        {
            var d = first.AddMonths(n);
            return d.AddDays(Math.Min(AccountDay??Day, DateTime.DaysInMonth(d.Year, d.Month)) - 1);
        }

        return At((t < At(0) ? -1 : 0) + shift);
    }

    public decimal Free => AllPaid ? 0 : Limit;
    public decimal Gb(Volume v) => (InOnly ? v.Down : v.Total) / 1_000_000_000m;
    public decimal Charge(decimal gb)
    {
        var paid = Math.Max(0, gb - Free);
        return Price * (Round ? Math.Ceiling(paid) : paid);
    }

    public decimal Cost(IEnumerable<Row> history, long from, long until)
    {
        return history.Where(r => r.Cat == 1 && r.K.T < until).GroupBy(r => Start(r.At)).Sum(g => Charge(Gb(g.SumV())) - Charge(Gb(g.Where(r => r.K.T < from).SumV())));
    }

    internal Action? Saved;
    public void Save()
    {
        Atomic(FileAt("settings.json"),this);
        Saved?.Invoke();
    }
}
