using Microsoft.Data.Sqlite;
namespace RTN;

static class AnalyticsTests
{
    internal static void Run(Action<bool, string> test)
    {
        Home = Path.Combine(Home, "analytics");
        Directory.CreateDirectory(Home);
        using (var old = new SqliteConnection("Data Source=" + FileAt("traffic.db") + ";Pooling=False"))
        {
            old.Open();
            using var sql = old.CreateCommand();
            sql.CommandText = "CREATE TABLE traffic(t INTEGER,c TEXT,a TEXT,d INTEGER,u INTEGER,PRIMARY KEY(t,c,a)) WITHOUT ROWID;INSERT INTO traffic VALUES(10,'RU','x',123,7);";
            sql.ExecuteNonQuery();
        }
        var settings = new Options { Limit = 95 };
        settings.Save();
        var journal = new Journal();
        journal.Won[4] = DateTime.Today;
        journal.Save();
        using (var db = new Store())
        {
            test(db.Read().SumV().Total == 130 && Directory.GetFiles(FileAt("backups")).Length == 1, "migration creates SQLite backup");
            test(db.Rates(1, 0, 100).Count == 0, "legacy peak unknown");
            var peaks = new Dictionary<PeakKey, long>();
            Row R(string c, string a, long n) => new(new(60, c, a), new(n, 0));
            EntityRates.Collect([R("RU", "a", 10), R("US", "a", 20), R("US", "b", 30), R("LAN", "a", 100)], 60, peaks);
            EntityRates.Collect([R("RU", "a", 20), R("US", "a", 1)], 60, peaks);
            db.Write(new(), new(), null, peaks);
            test(db.Rates(1, 60, 120)["a"] == 30, "app simultaneous peak excludes LAN");
            test(db.Rates(2, 60, 120)["US"] == 50 && db.Rates(2, 0, 60).Count == 0, "country peak and range boundary");
        }
        var backup = Store.Backup();
        using (var db = new Store()) db.Reset();
        Store.Restore(backup);
        using (var db = new Store()) test(db.Rates(1, 0, 120)["a"] == 30 && db.Read().SumV().Total == 130, "restore data and peaks");
        test(Load<Options>("settings.json").Limit == 95 && Load<Journal>("journal.json").Won[4] == DateTime.Today, "profile preserved");
        var site = new SiteMeter();
        var flow = new Flow(IPAddress.Loopback, 5000, IPAddress.Parse("8.8.8.8"), 443, 6);
        site.Visible = false;
        site.Add(new(flow, false, 400, 1, new("ytimg.com")), new(0, 400), false);
        site.Publish(2, 2);
        site.Visible = true; site.Publish(4, 2);
        test(site.Items.Single().Peak == 200 && site.Items.Single().Average == 100, "site peak while hidden and active average");
        test(site.Recent("YouTube", 4)[57] == 200, "site last minute");
        long h = Now - 3600;
        test(Observation.Gaps(new() { [h] = 60, [h + 180] = 60 }, h, h + 240).Single() == (h + 60, h + 180), "missing intervals");
        site.Clear();
        test(site.Items.Length == 0, "site reset");
        var first=Unix(new DateTime(2028,2,1,1,2,3));
        var end=Unix(new DateTime(2028,2,29,23,59,59));
        void AddSite(long now)
        {
            site.Add(new(flow,false,400,now,new("www.pingpong.net")),new(0,400),false);
            site.Publish(now,1);
        }
        site.Configure(false);
        AddSite(first);
        test(!File.Exists(FileAt("sites.db")),"session has no database");
        using(var old=new SqliteConnection("Data Source="+FileAt("sites.db")+";Pooling=False"))
        {
            old.Open();
            using var seed=old.CreateCommand();
            seed.CommandText="""
                CREATE TABLE samples(name TEXT,m INTEGER,f INTEGER,l INTEGER,d INTEGER,u INTEGER,p INTEGER,c TEXT,PRIMARY KEY(name,m)) WITHOUT ROWID;
                CREATE TABLE duration(month INTEGER PRIMARY KEY,sec REAL);
                INSERT INTO samples VALUES('old.net',$t,$t,$t,800,33,500,'CDN');
                INSERT INTO duration VALUES($t,10);
                """;
            seed.Parameters.AddWithValue("$t",first-first%60-86400);
            seed.ExecuteNonQuery();
        }
        SiteHistory.Prepare();
        SiteHistory.Prepare();
        site.Configure(true);
        site.Publish(first+1,3);
        site.Drain()!.Save();
        var migrated=site.Snapshot().Read(0,end+1,false);
        test(migrated.Items.Single(x=>x.Name=="old.net").Total.Total==833,"legacy month survives schema upgrade");
        test(migrated.Partial && migrated.Items.Single(x=>x.Name=="pingpong.net").Peak==400,"session promoted with partial label and peak");
        site=new SiteMeter();
        site.Configure(true);
        AddSite(end);
        site.Drain()!.Save();
        var month=Unix(new DateTime(2028,2,1));
        var all=site.Snapshot().Read(month,end+1,false);
        test(all.Items.Single().Total.Up==800 && all.Items.Single().Average==160,"monthly archive across restart");
        var activity=site.Snapshot().Read(month,end+1,false,"pingpong.net").Activity;
        test(activity.Count==2 && activity.Last().First==first && activity.First().Last==end,"first to last day");
        site.Publish(end+1);
        site.Drain()!.Save();
        site.Configure(false);
        AddSite(end+2);
        var snap=site.Snapshot();
        var before=File.ReadAllBytes(FileAt("sites.db"));
        bool consistent=true;
        for(int i=0;i<5;i++)
        {
            consistent&=snap.Read(0,end+3,true).Items.Single().Total.Up==800;
            consistent&=snap.Read(month,end+1,false).Items.Single().Total.Up==800;
            consistent&=snap.Read(end+1,end+3,false).Items.Single().Total.Up==400;
            consistent&=snap.Read(0,end+3,false).Items.Sum(x=>x.Total.Total)==2033;
        }
        test(consistent,"five cycles through session, prior month, new month and all time");
        test(before.SequenceEqual(File.ReadAllBytes(FileAt("sites.db"))),"switching periods does not write sites.db");
        site.Configure(true);site.Drain()!.Save();
        site.Configure(false);site.Configure(true);site.Drain()!.Save();
        test(site.Snapshot().Read(0,end+3,false).Items.Sum(x=>x.Total.Total)==2033,"reenabling never duplicates data");
        site=new SiteMeter();site.Configure(true);AddSite(end+5);site.Drain()!.Save();
        test(site.Snapshot().Read(0,end+6,true).Items.Single().Total.Up==400,"restart in same minute");
        SiteHistory.Expire(0,Local(end).AddYears(1));
        test(site.Snapshot().Read(0,end+6,false).Items.Sum(x=>x.Total.Total)==2433,"unlimited retention");
        SiteHistory.Expire(30,Local(end).Date.AddDays(30));
        test(site.Snapshot().Read(0,end+6,false).Items.Single().Total.Up==1200,"scheduled retention boundary");
        var memory=new SiteHistory("memory",false);
        memory.Add(first,"test.net",new(25,1),"");
        memory.Add(first+600,"test.net",new(50,2),"");
        memory.FoldVolatile(first+14400);
        test(memory.Pending.Count==1 && memory.Pending.Values.Single().Bytes.Total==78 &&
             memory.Pending.Values.Single().First==first && memory.Pending.Values.Single().Last==first+600,"coarsen session without losing bytes");
        var migratedOptions=JsonSerializer.Deserialize<Options>("""{"MonthlySites":true,"OpenPeriod":0,"Keep":90}""")!;
        test(migratedOptions.RecordSites && migratedOptions.OpenPeriod==0 && migratedOptions.Keep==90,"legacy settings preserved");
        SiteHistory.Delete();
        var offline=new Options();
        var token=offline.OnlineToken;
        offline.SetOffline(true);
        test(token.IsCancellationRequested && offline.OnlineToken.IsCancellationRequested,"cancel network in offline mode");
        offline.Save();
        test(Load<Options>("settings.json").OnlineToken.IsCancellationRequested,"persist offline preference");
        offline.SetOffline(false);
        test(!offline.OnlineToken.IsCancellationRequested,"resume network");
    }
}
