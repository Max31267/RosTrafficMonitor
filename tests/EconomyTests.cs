namespace RTN;
static class EconomyTests
{
    public static void Run(Action<bool,string> check)
    {
        var day=new DateTime(2028,2,29);
        var settings=new Options{Day=31};
        var rate=new Rate("Тест",1,10,20,1,2,false,false);
        var snap=Snapshot.Empty with {Time=Unix(day),Totals=Totals.Empty with {
            Today=new(default,new(2_000_000_000,2_000_000_000),default,default)}};
        Bill Sim(Rate r)=>Economy.Calculate(settings,snap,day,day,r);
        check(Economy.Calculate(settings,snap,day.AddDays(-1),day,rate).Partial,"missing observation");
        check(Sim(rate).Sum==75,"weighted progressive pricing");
        check(Sim(rate with {Incoming=true}).Sum==10,"tier boundary");
        check(Sim(rate with {Down=0,Up=0}).Sum==0,"zero rates");
        check(Sim(rate with {Free=3.99m,Round=true}).Sum==15,"round paid units only");
        check(settings.Contracts.Count==0 && settings.Price==150,"comparison isolated");
        check(Economy.Calculate(settings,snap,day,day).Partial,"missing contract");
        settings.Contracts.Add(day.AddDays(-1),rate);
        var past=new DayTotals(default,new(2_000_000_000,0),default,default);
        snap=snap with {Totals=snap.Totals with {Past=[new(day.AddDays(-1),past)]}};
        check(Economy.Calculate(settings,snap,day.AddDays(-1),day).Sum==85,"February cycle reset");
        var next=day.AddDays(1);
        settings.Contracts.Add(next,rate with {Down=1,Up=1});
        snap=snap with {Time=Unix(next),Totals=snap.Totals with {Past=[new(day,past)]}};
        check(Economy.Calculate(settings,snap,day,next).Sum==18,"switch without quota reset");
        check(Economy.Calculate(settings,snap,next,next).Sum==8,"prior usage outside range");
        var shares=new Dictionary<DateTime,(decimal PerGb,bool Incoming)>();
        Economy.Calculate(settings,snap,day,next,perDay:shares);
        check(shares[day].PerGb==5 && shares[next].PerGb==2,"daily contribution weights");
        settings.Profiles["Sample"]=rate;
        settings.DailyCaps["test.exe"]=1;
        settings.Save();
        var copy=Load<Options>("settings.json");
        check(copy.Profiles["Sample"]==rate && copy.Contracts[next].Down==1 &&
            copy.DailyCaps["test.exe"]==1,"economy settings round trip");
        File.Delete(FileAt("settings.json"));
        check(Economy.Target(new(1_000_000_000,0),new(3_000_000_000,0),50)==2,"target domestic volume");
    }
}
