namespace RTN;

sealed record Rate(string Name, decimal Free, decimal Down, decimal Up, decimal Step,
    decimal Factor, bool Round, bool Incoming)
{
    public decimal VolumeGb(Volume v)=>(Incoming?v.Down:v.Total)/1e9m;
    public decimal Units(decimal gb)
    {
        decimal paid=Math.Max(0,gb-Free);
        return Round?decimal.Ceiling(paid):paid;
    }
    public decimal PriceFor(Volume traffic,decimal previous)
    {
        decimal amount=VolumeGb(traffic);
        if(amount==0)return 0;
        decimal Weighted(decimal n)=>Step<=0?n:Math.Min(n,Step)+Math.Max(0,n-Step)*Factor;
        var rate=(traffic.Down*Down+(Incoming?0:traffic.Up*Up))/(amount*1e9m);
        return (Weighted(Units(previous+amount))-Weighted(Units(previous)))*rate;
    }
    public static Rate Legacy(Options o) => new("Исходный",o.Free,o.Price,o.Price,0,1,o.Round,o.InOnly);
}

sealed record Bill(decimal Usage, decimal Paid, decimal Units, decimal Sum, bool Partial);

static class Economy
{
    // Daily aggregates have no packet order. Split each priced increment by direction.
    public static Bill Calculate(Options o, Snapshot snapshot, DateTime first, DateTime last, Dictionary<DateTime,(decimal PerGb,bool Incoming)>? perDay=null)
    {
        var today=Local(snapshot.Time).Date;
        var periods=new Options {Day=o.AccountDay ?? o.Day};
        var changes=o.Contracts.OrderBy(x=>x.Key).ToArray();
        int next=0;
        Rate? rate=changes.Length==0?Rate.Legacy(o):null;
        decimal used=0, paid=0, units=0, sum=0, cursor=0;
        DateTime cycle=default;
        bool partial=changes.Length>0 && changes[0].Key>first;
        // Missing observations can affect the quota even before the selected range.
        if(first<=today)
        {
            var since=periods.Start(first);
            if(changes.Length>0 && changes[0].Key>since)since=changes[0].Key;
            for(var d=since;d<=last && d<=today;d=d.AddDays(1))
            {
                long seconds=d==today?snapshot.Time-Unix(d):Unix(d.AddDays(1))-Unix(d);
                var covered=d==today?snapshot.Totals.TodayCoverage:snapshot.Totals.PastCoverage.GetValueOrDefault(d);
                if(covered<seconds){partial=true;break;}
            }
        }
        decimal subtotal=0;
        void Visit(DateTime day, Volume traffic)
        {
            if(day>last)return;
            while(next<changes.Length && changes[next].Key<=day) rate=changes[next++].Value;
            if(rate==null)return;
            var start=periods.Start(day);
            if(start!=cycle){cycle=start;cursor=0;subtotal=0;}
            decimal amount=rate.VolumeGb(traffic);
            if(amount==0)return;
            decimal before=cursor;
            cursor+=amount;
            decimal charge=rate.PriceFor(traffic,before);
            decimal delta=Money(subtotal+charge)-Money(subtotal);
            subtotal+=charge;
            if(day<first)return;
            used+=amount;
            paid+=Math.Max(0,cursor-rate.Free)-Math.Max(0,before-rate.Free);
            units+=rate.Units(cursor)-rate.Units(before);
            sum+=delta;
            if(perDay!=null)perDay[day]=(charge/amount,rate.Incoming);
        }
        foreach(var (day,v) in snapshot.Totals.Past)Visit(day,v.Abroad);
        Visit(today,snapshot.Totals.Today.Abroad);
        return new(used,paid,units,decimal.Round(sum,2,MidpointRounding.AwayFromZero),partial);
    }

    public static decimal Money(decimal value)=>decimal.Round(value,2,MidpointRounding.AwayFromZero);

    public static decimal Target(Volume local,Volume abroad,decimal percent) =>
        Math.Max(0,(abroad.Total*percent/(100-percent)-local.Total)/1e9m);
}
