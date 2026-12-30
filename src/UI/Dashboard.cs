using CommunityToolkit.Mvvm.ComponentModel;

namespace RTN;

sealed class Dashboard(ICollector engine, Options o) : ObservableObject
{
    public Snapshot S = Snapshot.Empty;
    public Row[] Web = [], Chart = [];
    public Volume[] Amount = new Volume[4], Speed = new Volume[4];
    public Volume Total, Rate;
    public decimal Used, Cost, Remaining, Percent, Average, Current, Forecast;
    public DateTime Start, End;
    public int Period = o.OpenPeriod is >=0 and <=9 ? o.OpenPeriod : 5;
    public DateTime From = o.RangeStart??DateTime.Today.AddDays(-6), To = o.RangeEnd??DateTime.Today;
    public long Begin, Until;
    public bool IncludesNow=>Begin<=S.Time && S.Time<Until;
    public Row[] PeriodLive=>IncludesNow?S.Live:[];
    string status = "";
    public string Status { get => status; private set => SetProperty(ref status, value); }

    public readonly TariffService Billing = new();
    internal readonly HistoryReader history = new();
    int cacheGeneration;
    public void ClearCache(){history.Dispose();history.Cache.Clear();cached=null;}
    public long Previous, Version;
    public bool Loading,Detail;
    long revision = -1;
    PeriodData? cached;
    public Dictionary<string,long> Peaks=new();
    public double? EntityPeak(string key)=>Peaks.TryGetValue(key,out long v)?Scale(v):null;

    public void Release()
    {
        history.Dispose();
        Peaks.Clear();
        cached = null;
        Web = Chart = [];
        Array.Clear(Amount);
        Total = default;
        revision = -1;
        Loading = false;
    }

    public void RefreshLive()
    {
        S = engine.Current;
        Array.Clear(Speed);
        foreach (var r in S.Live) Speed[r.Cat] += r.V;
        Rate = Speed[0] + Speed[1] + Speed[2];
        Billing.Update(o, S.Totals, Local(S.Time));
        Start = Billing.Start;
        End = Billing.End;
        Used = Billing.Used;
        Cost = o.Charge(Used);
        Remaining = Math.Max(0, o.Free - Used);
        Percent = 100 * Used / Math.Max(.001m, o.Limit);
        Average = S.Totals.Covered < 60 ? -1 : o.Gb(S.Totals.Week) / 604800;
        Current = o.Gb(Speed[1]);
        // Seven calendar days already include the user's usual idle hours.
        Forecast = Used + Math.Max(0,Average) * Math.Max(0,Unix(End)-S.Time);
    }

    public decimal PeriodCost() => Billing.Cost(o, S, Begin, Until, Amount[1]);
    public void Update(int page = 0, bool dayGraph = false)
    {
        RefreshLive();
        if(cacheGeneration!=engine.CacheGeneration){ClearCache();cacheGeneration=engine.CacheGeneration;}
        history.Cache.Configure(o);
        var n = engine.Net;
        var now = Local(S.Time);
        var today = now.Date;
        DateTime month = new(today.Year, today.Month, 1);
        (Begin, Until) = Period switch
        {
            0 => (S.Session, S.Time + 1),
            1 => (S.Time - 3600, S.Time + 1),
            2 => (Unix(today), S.Time + 1),
            3 => (Unix(today.AddDays(-1)), Unix(today)),
            4 => (Unix(today.AddDays(-6)), S.Time + 1),
            5 => (Unix(month), S.Time + 1),
            6 => (Unix(month.AddMonths(-1)), Unix(month)),
            7 => (0L, S.Time + 1),
            8 => (Unix(From), Unix(To.AddDays(1))),
            _ => (Unix(new DateTime(today.Year, 1, 1)), S.Time + 1)
        };
        var state = n.Paused ? L("Dashboard55") : !Network.Installed ? L("Dashboard56") : n.Active ? L("Dashboard57") + n.Status : L("Dashboard58");
        Status = string.Join("    /    ", new[] { state, o.RecordTraffic?"":"Общая запись выключена", engine.GeoDate == "—" ? L("Dashboard59") : "DB-IP  " + engine.GeoDate, n.Fault, engine.GeoError, engine.Error, engine.WriteError, engine.OwnerError, history.Error }.Where(x => x != ""));
        if (page is 5 or 7 or 9 or 10 or 11)
        {
            Release();
            return;
        }

        long prior = 0, prevEnd = 0;
        if (!engine.TryWindow(out var window)) { Loading = true; return; }
        var (cut, hot) = window;
        if (page == 8 && Begin > 0)
        {
            prior = Period switch
            {
                5 or 6 => Unix(Local(Begin).AddMonths(-1)),
                9 => Unix(Local(Begin).AddYears(-1)),
                _ => Begin - (Until - Begin)
            };
            prevEnd = Math.Min(Begin, prior + (Until - Begin));
            // Do not restart a report query every second.
            prior = prior - prior % 60;
            prevEnd = prevEnd - prevEnd % 60;
        }
        var slice = Detail ? Slice.Hours : page switch { 6 when Until-Begin<=86401 || S.Totals.Past.Length==0 => Slice.Hours, 1 when o.Level==3 && o.Jokes.Apps => Slice.Shifts, 1 or 2 or 6 => Slice.Days, 4 or 8 or 12 => Slice.Hours, _ => Slice.Pairs };
        long start = Period == 1 ? Begin - Begin % 60 : Begin;
        long chartStart = dayGraph ? S.Time - S.Time % 300 - 86400 : 0;
        var request = new Request(start, Math.Min(cut, Until), slice, chartStart, prior, Math.Min(prevEnd, cut), dayGraph ? cut : 0,page);
        var data = history.Read(request);
        Loading = data == null;
        if(data==null)
        {
            if(page==6 && Period is 2 or 5 && cached==null){
                var value=S.Totals.Today;
                if(Period==5)
                    foreach(var (day,totals) in S.Totals.Past.Reverse())
                    {
                        if(day<month)break;
                        for(int i=0;i<4;i++)value=value.Add(i,totals[i]);
                    }
                Web=value.Rows(Begin)[..3];
                for(int i=0;i<4;i++)Amount[i]=value[i];
                Total=value.Web;
            }
            return;
        }
        if (revision == S.Revision && cached == data && Period != 1) return;
        revision = S.Revision;
        cached = data;
        if(page is 1 or 2){
            Peaks=new(data.Rates);
            engine.MergeRates(Peaks,page,start,Until);
        }
        Version++;
        Previous = data.Previous + hot.Web().Between(prior, prevEnd).SumV().Total;
        Chart = dayGraph ? data.Chart.Concat(hot).ToArray() : [];
        var selected = hot.Between(start, Until);
        Web = data.Rows.Concat(selected).Web().ToArray();
        Array.Clear(Amount);
        foreach (var r in Web) Amount[r.Cat] += r.V;
        Amount[3] = data.Rows.Where(r => r.Cat == 3).SumV() + selected.Where(r => r.Cat == 3).SumV();
        Total = Amount[0] + Amount[1] + Amount[2];
    }

    public string Size(long bytes)
    {
        double u=o.Binary ? 1024 : 1000;
        if(bytes<u) return L("Dashboard60",bytes);
        int power=1;
        double amount=bytes/u;
        while(power<4 && amount>=u){amount/=u;power++;}
        string key=power switch{
            1=>o.Binary?"Dashboard61":"Dashboard62",
            2=>o.Binary?"Dashboard63":"Dashboard64",
            3=>o.Binary?"Dashboard65":"Dashboard66",
            _=>o.Binary?"SizeTiB":"SizeTB"};
        return amount.ToString(amount>=100?"N1":"N2")+" "+L(key);
    }

    public double Scale(long v) => v / (o.Bits ? 125000d : 1000000d);
    public string SpeedText(long v) => Scale(v).ToString("N3") + (o.Bits ? L("Dashboard67") : L("Dashboard68"));
    public string Both(Volume v) => "↓ " + SpeedText(v.Down) + "    ↑ " + SpeedText(v.Up);
    public string Eta(decimal gb, decimal rate)
    {
        if (gb <= 0)
            return L("Dashboard69");
        if (rate < 0)
            return L("Charts45");
        if (rate == 0 || gb / rate > Unix(End) - S.Time)
            return L("Dashboard70");
        return Local(S.Time + (long)(gb / rate)).ToString("dd MMM HH:mm");
    }

    public string BudgetEnd(decimal rate) => o.Price == 0 ? "—" : Eta((o.AllPaid ? 0 : o.Limit) + (o.Round ? Math.Max(0, Math.Ceiling(o.Budget / o.Price) - 1) : o.Budget / o.Price) - Used, rate);
    public string[] Categories => o.Humor ? [L("Dashboard71"), L("Dashboard72"), L("Dashboard73"), L("Dashboard74")] : Neutral;

    public static readonly string[] Neutral = [L("Dashboard75"), L("Charts20"), L("Dashboard76"), L("Dashboard77")];
    public static string Country(string code)
    {
        if (code == "??")
            return L("Dashboard78");
        if (code == "LAN")
            return L("Dashboard79");
        try
        {
            if (CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru")
            {
                var key = "Region" + code;
                var localized = L(key);
                if (localized != key) return localized;
            }
            return new RegionInfo(code).DisplayName;
        }
        catch
        {
            return code;
        }
    }

    public static string AppName(string s) => s.Length == 0 ? L("Dashboard78") : s;
    public static string Pct(double? x) => x == null ? L("Charts45") : x.Value.ToString("N2") + " %";
    public static string Rank(double x) => new[]
    {
        L("Dashboard80"),
        L("Dashboard81"),
        L("Dashboard82"),
        L("Dashboard83"),
        L("Dashboard84"),
        L("Dashboard85"),
        L("Dashboard86"),
        L("Dashboard87"),
        L("Dashboard88"),
        L("Dashboard89"),
        L("Dashboard90")
    }[new[] { 5, 15, 30, 45, 55, 70, 85, 95, 99, 100 }.Count(v => x >= v)];
}
