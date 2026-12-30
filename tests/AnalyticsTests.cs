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
        AddSite(first);
        test(!File.Exists(FileAt("sites.db")),"session has no database");
        site.Configure(true,first);
        AddSite(first);
        site.Publish(first+1,3);
        site.Drain()!.Save();
        site=new SiteMeter();
        site.Configure(true,end);
        AddSite(end);
        site.Drain()!.Save();
        test(site.Items.Single().Total.Up==800 && site.Items.Single().Peak==400,"restart preserves calendar month");
        test(site.Items.Single().Average==160,"monthly site average survives restart");
        var activity=SiteHistory.Read("pingpong.net",SiteHistory.Month(end));
        test(activity.Count==2 && activity.Last().First==first && activity.First().Last==end,"first to last day");
        site.Publish(end+1);
        site.Drain()!.Save();
        test(site.Items.Length==0 && SiteHistory.Read("pingpong.net",0).Count==0,"month purge");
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
