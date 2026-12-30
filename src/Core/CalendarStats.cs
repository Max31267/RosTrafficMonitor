namespace RTN;

static class CalendarStats
{
    public static DateTime Monday(DateTime date)=>date.Date.AddDays(-((int)date.DayOfWeek+6)%7);
    public static DateTime Floor(DateTime t,int unit)=>unit switch
    {
        0=>t.Date.AddHours(t.Hour),1=>t.Date,2=>Monday(t),
        3=>new(t.Year,t.Month,1),_=>new(t.Year,1,1)
    };
    public static DateTime Next(DateTime start,int unit,int count=1)=>unit switch
    {
        0=>start.AddHours(count),1=>start.AddDays(count),2=>start.AddDays(7*count),
        3=>start.AddMonths(count),_=>start.AddYears(count)
    };
    public static int Scale(DateTime first,DateTime last)
    {
        double days=(last-first).TotalDays;
        return days<=1?0:days<28?1:days<112?2:last<=first.AddYears(2)?3:4;
    }
    public sealed record Summary(Dictionary<DateTime,long> Hours,string App,long AppBytes,string Country,long CountryBytes,long Unknown,long Located);
    public static Summary Calculate(Row[] rows,CancellationToken cancel)
    {
        Dictionary<DateTime,long> hours=new();
        Dictionary<string,long> apps=new(),countries=new();
        long unknown=0,located=0;
        foreach(var row in rows)
        {
            cancel.ThrowIfCancellationRequested();
            long size=row.V.Total;
            var hour=Floor(row.At,0);
            hours[hour]=hours.GetValueOrDefault(hour)+size;
            if(row.K.App.Length>0)apps[row.K.App]=apps.GetValueOrDefault(row.K.App)+size;
            else unknown+=size;
            if(row.Cat<2){located+=size;countries[row.K.Country]=countries.GetValueOrDefault(row.K.Country)+size;}
        }
        static string Best(Dictionary<string,long> values)=>values.Count==0?"":values.MaxBy(x=>x.Value).Key;
        var app=Best(apps);
        var country=Best(countries);
        return new(hours,app,apps.GetValueOrDefault(app),country,countries.GetValueOrDefault(country),unknown,located);
    }
}
