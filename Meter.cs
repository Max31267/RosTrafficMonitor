using Microsoft.Data.Sqlite;

namespace RTN;
readonly record struct Volume(long Down, long Up)
{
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

sealed class Options
{
    public Dictionary<string,TableFilter> Tables { get; set; } = new();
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
    public bool Arcs { get; set; } = true;
    public double Lat { get; set; } = 56.01;
    public double Lon { get; set; } = 92.87;

    public DateTime Start(DateTime t, int shift = 0)
    {
        DateTime first = new(t.Year, t.Month, 1);
        DateTime At(int n)
        {
            var d = first.AddMonths(n);
            return d.AddDays(Math.Min(Day, DateTime.DaysInMonth(d.Year, d.Month)) - 1);
        }

        return At((t < At(0) ? -1 : 0) + shift);
    }

    public decimal Gb(Volume v) => (InOnly ? v.Down : v.Total) / 1_000_000_000m;
    public decimal Charge(decimal gb)
    {
        var paid = Math.Max(0, gb - (AllPaid ? 0 : Limit));
        return Price * (Round ? Math.Ceiling(paid) : paid);
    }

    public decimal Cost(IEnumerable<Row> history, long from, long until)
    {
        return history.Where(r => r.Cat == 1 && r.K.T < until).GroupBy(r => Start(r.At)).Sum(g => Charge(Gb(g.SumV())) - Charge(Gb(g.Where(r => r.K.T < from).SumV())));
    }

    public void Save() => Atomic(FileAt("settings.json"), this);
}

sealed class Store : IDisposable
{
    readonly SqliteConnection db = new(new SqliteConnectionStringBuilder { DataSource = FileAt("traffic.db"), Pooling = false }.ToString());
    SqliteCommand Cmd(string sql)
    {
        var c = db.CreateCommand();
        c.CommandText = sql;
        return c;
    }

    public Store()
    {
        db.Open();
        using var c = Cmd("""
 PRAGMA journal_mode=WAL;
 CREATE TABLE IF NOT EXISTS traffic(t INTEGER,c TEXT,a TEXT,d INTEGER,u INTEGER,PRIMARY KEY(t,c,a)) WITHOUT ROWID;
 CREATE TABLE IF NOT EXISTS peaks(t INTEGER PRIMARY KEY,ru INTEGER,foreignBytes INTEGER,misc INTEGER,lan INTEGER,web INTEGER);
 CREATE TABLE IF NOT EXISTS coverage(t INTEGER PRIMARY KEY,n INTEGER);
 """);
        c.ExecuteNonQuery();
    }

    public IEnumerable<Row> Read()
    {
        using var c = Cmd("SELECT * FROM traffic");
        using var r = c.ExecuteReader();
        while (r.Read())
            yield return new(new(r.GetInt64(0), r.GetString(1), r.GetString(2)), new(r.GetInt64(3), r.GetInt64(4)));
    }

    public Dictionary<long, long> Coverage()
    {
        using var c = Cmd("SELECT * FROM coverage");
        using var r = c.ExecuteReader();
        var result = new Dictionary<long, long>();
        while (r.Read())
            result.Add(r.GetInt64(0), r.GetInt64(1));
        return result;
    }

    public Dictionary<long, long[]> Peaks()
    {
        using var c = Cmd("SELECT * FROM peaks");
        using var r = c.ExecuteReader();
        var result = new Dictionary<long, long[]>();
        while (r.Read())
            result.Add(r.GetInt64(0), [r.GetInt64(1), r.GetInt64(2), r.GetInt64(3), r.GetInt64(4), r.GetInt64(5)]);
        return result;
    }

    public void Write(Dictionary<Key, Volume> batch, Dictionary<long, long> times, Dictionary<long, long[]>? peaks = null)
    {
        using var tx = db.BeginTransaction();
        using var c = Cmd("INSERT INTO traffic VALUES($t,$c,$a,$d,$u) ON CONFLICT DO UPDATE SET d=excluded.d,u=excluded.u");
        c.Transaction = tx;
        foreach (var(k, v)in batch)
        {
            c.Parameters.Clear();
            c.Parameters.AddWithValue("$t", k.T);
            c.Parameters.AddWithValue("$c", k.Country);
            c.Parameters.AddWithValue("$a", k.App);
            c.Parameters.AddWithValue("$d", v.Down);
            c.Parameters.AddWithValue("$u", v.Up);
            c.ExecuteNonQuery();
        }

        using var p = Cmd("INSERT OR REPLACE INTO peaks VALUES($t,$a,$b,$c,$d,$e)");
        p.Transaction = tx;
        if (peaks != null)
            foreach (var(t, values)in peaks)
            {
                p.Parameters.Clear();
                p.Parameters.AddWithValue("$t", t);
                for (int i = 0; i < 5; i++)
                    p.Parameters.AddWithValue("$" + (char)('a' + i), values[i]);
                p.ExecuteNonQuery();
            }

        using var h = Cmd("INSERT OR REPLACE INTO coverage VALUES($t,$n)");
        h.Transaction = tx;
        foreach (var(t, n)in times)
        {
            h.Parameters.Clear();
            h.Parameters.AddWithValue("$t", t);
            h.Parameters.AddWithValue("$n", n);
            h.ExecuteNonQuery();
        }

        tx.Commit();
    }

    public void Compact(int days)
    {
        var cutoff = Unix(DateTime.Today.AddDays(-8));
        var expire = days > 0 ? Unix(DateTime.Today.AddDays(-days)) : 0;
        using var tx = db.BeginTransaction();
        using var c = Cmd("""
 DELETE FROM traffic WHERE t<$expire;
 DELETE FROM coverage WHERE t<$expire;
 DELETE FROM peaks WHERE t<$expire;
 CREATE TEMP TABLE hours AS SELECT t-t%3600 t,sum(n) n FROM coverage WHERE t<$cut GROUP BY 1;
 DELETE FROM coverage WHERE t<$cut;
 INSERT INTO coverage SELECT * FROM hours;
 DROP TABLE hours;
 CREATE TEMP TABLE old AS SELECT t-t%3600 t,c,a,sum(d) d,sum(u) u FROM traffic WHERE t<$cut GROUP BY 1,c,a;
 DELETE FROM traffic WHERE t<$cut;
 INSERT INTO traffic SELECT * FROM old;
 DROP TABLE old;
 """);
        c.Transaction = tx;
        c.Parameters.AddWithValue("$cut", cutoff);
        c.Parameters.AddWithValue("$expire", expire);
        c.ExecuteNonQuery();
        tx.Commit();
    }

    public void Reset()
    {
        using var c = Cmd("DELETE FROM traffic;DELETE FROM coverage;DELETE FROM peaks;");
        c.ExecuteNonQuery();
    }

    public void Dispose() => db.Dispose();
}

