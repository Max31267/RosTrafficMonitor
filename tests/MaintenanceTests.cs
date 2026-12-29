using Microsoft.Data.Sqlite;

namespace RTN;

static class MaintenanceTests
{
    public static void Run(Action<bool, string> check)
    {
        long today = Unix(DateTime.Today);
        using (var db = new Store())
        {
            db.Reset();
            var old = Unix(DateTime.Today.AddDays(-11));
            old -= old % 3600;
            var t = old + 65;
            var a = new Key(t, "RU", "example");
            var b = a with { T = t + 60 };
            var c = new Key(today, "US", "app");
            db.Write(new() { [a] = new(100, 50), [b] = new(200, 20), [c] = new(40_000_000_000, 0) }, new() { [t] = 10, [t + 60] = 11 });
            db.Compact(365);
            check(db.Read().Count() == 2 && db.Read().Single(x => x.Cat == 0).V == new Volume(300, 70)
                && db.Coverage()[old] == 21, "compact old rows / coverage");
            db.Compact(365);
            check(db.Read().SumV().Total == 40_000_000_370 && db.FreshSession(today) > today, "repeat compact / restart collision");
            var book = new CounterBook(db, today, today + 1);
            book.Add(new(new(today + 1, "DE", "other"), new(15_000_000_000, 0)));
            book.Add(new(new(today + 1, "LAN", "local"), new(5, 2)));
            book.Observe(today);
            var view = book.Get(today + 2);
            check(view.Today.Web.Total == 55_000_000_000 && view.Today.Lan.Total == 7 && view.Countries.Count == 3
                && view.Apps == 3 && view.Week.Total == 55_000_000_000 && view.Covered == 1, "rolling totals / apps / LAN");
            var options = new Options();
            var billing = new TariffService();
            billing.Update(options, view, Local(today + 2));
            var snap = new Snapshot(today + 2, [], 0, today + 1, view, new(new(), new()), 0, 0, 1);
            check(billing.Used == 55 && billing.Paid == 750 && billing.Cost(options, snap, today + 1, today + 3) == 750, "same-day session tariff");
            options.AllPaid = true;
            billing.Update(options, view, Local(today + 2));
            check(options.Free == 0 && billing.Paid == 8250 && billing.Cost(options, snap, today + 1, today + 3) == 2250, "tariff from first byte / change");
            var next = book.Get(Unix(DateTime.Today.AddDays(1)));
            check(next.Today.Web.Total == 0 && next.Past.Last().Value.Web.Total == 55_000_000_000, "midnight rollover");
            check(book.Get(today + 604803).Week.Total == 0 && book.Get(today + 604803).Covered == 0, "seven day expiry");
            foreach (var kind in Enum.GetValues<Slice>().Where(k => k != Slice.Week))
                check(db.Read(slice: kind).SumV() == new Volume(40_000_000_300, 70), "query totals " + kind);

            db.Compact(9);
            check(db.Read().Single().K == c && db.Coverage().Count == 0, "retention");
            db.Reset();
        }

        var line = new Timeline(new(), new());
        var first = new Sample(today + 13 * 3600 + 50 * 60, [new(10_000_000, 0), default, default, default], default);
        long end = today + 14 * 3600 + 30 * 60;
        line.Record(first, today + 13 * 3600, [10_000_000, 0, 0, 0, 10_000_000]);
        line.Record(new(end, [new(1_000_000, 0), default, default, default], default), today + 14 * 3600, [1_000_000, 0, 0, 0, 1_000_000]);
        check(line.Peak(end - 3600, end + 1, 4) == 10_000_000, "rolling peak across hour");
        check(new Volume(500, 200).PerSecond(2) == new Volume(250, 100), "elapsed rate");
        for (int i = 1; i <= 3602; i++) line.Record(new(end + i, first.Values, new(2, 1)), end, [1, 0, 0, 0, 1]);
        check(line.Recent(0).Length == 3600 && line.LastMinute(end + 3602) == (118, 180), "ring wrap / recent volume");

        var remote = new Flow(IPAddress.Loopback, 0, IPAddress.Parse("8.8.8.8"), 443, 6);
        var lan = remote with { Remote = IPAddress.Loopback };
        var opt = new Options { Quiet = true, Configured = false };
        using (var engine = new Engine(opt))
        {
            var vm = new Dashboard(engine, opt);
            void Send(Flow flow, bool down, int size, int? generation = null)
            {
                if (!engine.Net.Queue.Writer.TryWrite(new(flow, down, size, Now, Generation: generation ?? engine.Net.Generation)))
                    throw new Exception("Test queue full");
            }
            Send(remote, true, 500);
            if (!SpinWait.SpinUntil(() => engine.Current.Totals.Today.Web.Total == 500, TimeSpan.FromSeconds(8)))
                throw new Exception("Traffic not published: " + engine.Error);
            using var link = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = FileAt("traffic.db"), Pooling = false }.ToString());
            link.Open();
            void Sql(string text)
            {
                using var cmd = link.CreateCommand();
                cmd.CommandText = text;
                cmd.ExecuteNonQuery();
            }
            Sql("CREATE TRIGGER reject_batch BEFORE INSERT ON peaks BEGIN SELECT RAISE(ABORT,'rollback test'); END;");
            bool failed = false;
            try { engine.Flush(); } catch (SqliteException) { failed = true; }
            using var read = new Store(true);
            check(failed && !read.Read().Any(), "failed write rolls back entire transaction");
            Sql("DROP TRIGGER reject_batch");
            engine.Flush();
            engine.Flush();
            check(read.Read().SumV().Total == 500, "retry once, no duplication");
            Send(remote, false, 50);
            bool updated = SpinWait.SpinUntil(() =>
            {
                vm.Update();
                return !vm.Loading && vm.Total.Total == 550;
            }, TimeSpan.FromSeconds(8));
            check(updated, "consistent dirty interval overlay");
            vm.Period = 3;
            vm.Update();
            vm.Period = 7;
            check(SpinWait.SpinUntil(() => { vm.Update(); return !vm.Loading && vm.Total.Total == 550; }, TimeSpan.FromSeconds(8)),
                "cancel old view / keep selected period");
            check(AchievementService.Goals(vm, opt).Select(x => x.Id).SequenceEqual(Enumerable.Range(0, 66)), "stable achievement IDs");
            vm.Release();
            int gen = engine.Net.Generation;
            engine.Reset();
            Send(remote, true, 12345, gen);
            for (int i = 0; i < 2000; i++)
            {
                Send(remote, true, 50);
                Send(lan, false, 10);
            }
        }
        using (var verify = new Store(true))
        {
            var all = verify.Read().ToArray();
            check(all.Web().SumV() == new Volume(100000, 0) && all.SumV() == new Volume(100000, 20000),
                "reset generation / drain on exit / byte direction");
        }
        using (var engine = new Engine(opt))
        {
            check(engine.Current.Totals.Today.Web.Total == 100000 && engine.Current.Totals.Today.Lan.Total == 20000,
                "same minute restart / restored counters");
            var vm = new Dashboard(engine, opt);
            vm.RefreshLive();
            var journal = new Journal();
            opt.Humor = false;
            opt.Events = false;
            var counts = new List<string>();
            vm.S = vm.S with { FastDown = 1_000_000_000 };
            var alerts = new NotificationService();
            alerts.Evaluate(vm, opt, journal, counts.Add, false);
            alerts.Evaluate(vm, opt, journal, counts.Add, false);
            check(counts.Count == 1 && journal.Won.ContainsKey(8), "neutral medals / no repetition");
        }
    }
}
