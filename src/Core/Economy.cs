namespace RTN;

sealed record Rate(string Name, decimal Free, decimal Down, decimal Up, decimal Step,
    decimal Factor, bool Round, bool Incoming)
{
    public static Rate Legacy(Options o) => new("Исходный",o.Free,o.Price,o.Price,0,1,o.Round,o.InOnly);
}

sealed record Bill(decimal Usage, decimal Paid, decimal Units, decimal Sum, bool Partial);

static class Economy
{
    // Daily aggregates have no packet order. Split each priced increment by direction.
    public static Bill Calculate(Options o, Snapshot snapshot, DateTime first, DateTime last, Rate? scenario=null, Dictionary<DateTime,(decimal PerGb,bool Incoming)>? perDay=null)
    {
        var today=Local(snapshot.Time).Date;
        var periods=new Options {Day=o.AccountDay ?? o.Day};
        var changes=o.Contracts.OrderBy(x=>x.Key).ToArray();
        int next=0;
        Rate? rate=scenario;
        decimal used=0, paid=0, units=0, sum=0, cursor=0;
        DateTime cycle=default;
        bool partial=scenario==null && (changes.Length==0 || changes[0].Key>first);
        // Missing observations can affect the quota even before the selected range.
        if(first<=today)
        {
            var since=periods.Start(first);
            if(scenario==null && changes.Length>0 && changes[0].Key>since)since=changes[0].Key;
            for(var d=since;d<=last && d<=today;d=d.AddDays(1))
            {
                long seconds=d==today?snapshot.Time-Unix(d):Unix(d.AddDays(1))-Unix(d);
                var covered=d==today?snapshot.Totals.TodayCoverage:snapshot.Totals.PastCoverage.GetValueOrDefault(d);
                if(covered<seconds){partial=true;break;}
            }
        }
        void Visit(DateTime day, Volume traffic)
        {
            if(day>last)return;
            if(scenario==null)
                while(next<changes.Length && changes[next].Key<=day) rate=changes[next++].Value;
            if(rate==null)return;
            var start=periods.Start(day);
            if(start!=cycle){cycle=start;cursor=0;}
            decimal down=traffic.Down/1e9m, up=rate.Incoming?0:traffic.Up/1e9m;
            decimal amount=down+up;
            if(amount==0)return;
            decimal before=Math.Max(0,cursor-rate.Free);
            cursor+=amount;
            decimal after=Math.Max(0,cursor-rate.Free);
            if(day<first)return;
            decimal PriceUnits(decimal n)=>rate.Round?decimal.Ceiling(n):n;
            decimal Weighted(decimal n)=>rate.Step<=0?n:Math.Min(n,rate.Step)+Math.Max(0,n-rate.Step)*rate.Factor;
            used+=amount;
            paid+=after-before;
            units+=PriceUnits(after)-PriceUnits(before);
            decimal charge=(Weighted(PriceUnits(after))-Weighted(PriceUnits(before)))*(down*rate.Down+up*rate.Up)/amount;
            sum+=charge;
            if(perDay!=null)perDay[day]=(charge/amount,rate.Incoming);
        }
        foreach(var (day,v) in snapshot.Totals.Past)Visit(day,v.Abroad);
        Visit(today,snapshot.Totals.Today.Abroad);
        return new(used,paid,units,decimal.Round(sum,2,MidpointRounding.AwayFromZero),partial);
    }

    public static decimal Target(Volume local,Volume abroad,decimal percent) =>
        Math.Max(0,(abroad.Total*percent/(100-percent)-local.Total)/1e9m);
}
