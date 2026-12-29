using Microsoft.Data.Sqlite;

namespace RTN;

sealed partial class Store : IDisposable
{
    readonly SqliteConnection db = new(new SqliteConnectionStringBuilder { DataSource = FileAt("traffic.db"), Pooling = false }.ToString());
    SqliteCommand Cmd(string sql)
    {
        var c = db.CreateCommand();
        c.CommandText = sql;
        return c;
    }

    public Store(bool reader = false)
    {
        if (reader) db.ConnectionString = new SqliteConnectionStringBuilder(db.ConnectionString) { Mode = SqliteOpenMode.ReadOnly }.ToString();
        db.Open();
        if (reader) return;
        using var c = Cmd("""
 PRAGMA journal_mode=WAL;
 CREATE TABLE IF NOT EXISTS maintenance(id INTEGER PRIMARY KEY,cut INTEGER);
 CREATE TABLE IF NOT EXISTS traffic(t INTEGER,c TEXT,a TEXT,d INTEGER,u INTEGER,PRIMARY KEY(t,c,a)) WITHOUT ROWID;
 CREATE TABLE IF NOT EXISTS peaks(t INTEGER PRIMARY KEY,ru INTEGER,foreignBytes INTEGER,misc INTEGER,lan INTEGER,web INTEGER);
 CREATE TABLE IF NOT EXISTS coverage(t INTEGER PRIMARY KEY,n INTEGER);
 """);
        c.ExecuteNonQuery();
        Migrate();
    }

    public long FreshSession(long time)
    {
        using var c = Cmd("SELECT max(t) FROM (SELECT max(t) t FROM traffic WHERE t BETWEEN $t AND $top UNION ALL SELECT max(t) FROM peaks WHERE t BETWEEN $t AND $top)");
        c.Parameters.AddWithValue("$t", time);
        c.Parameters.AddWithValue("$top", time + 60);
        return c.ExecuteScalar() is long t ? t + 1 : time;
    }

    public IEnumerable<Row> Read(long from = 0, long until = long.MaxValue, Slice slice = Slice.Raw,
        CancellationToken cancel = default)
    {
        using var c = Cmd(slice switch
        {
            Slice.Pairs => "SELECT min(t),c,a,sum(d),sum(u) FROM traffic WHERE t>=$l AND t<$h GROUP BY c,a",
            Slice.Shifts => "SELECT min(t),c,a,sum(d),sum(u) FROM traffic WHERE t>=$l AND t<$h GROUP BY date(t,'unixepoch','localtime'),cast(strftime('%H',t,'unixepoch','localtime') as integer)<6,c,a",
            Slice.Days => "SELECT min(t),c,a,sum(d),sum(u) FROM traffic WHERE t>=$l AND t<$h GROUP BY date(t,'unixepoch','localtime'),c,a",
            Slice.Hours => "SELECT min(t),c,a,sum(d),sum(u) FROM traffic WHERE t>=$l AND t<$h GROUP BY t/3600,c,a",
            Slice.FiveMinutes => "SELECT t-t%300,c,'',sum(d),sum(u) FROM traffic WHERE t>=$l AND t<$h GROUP BY 1,c",
            Slice.Countries => "SELECT min(t),c,'',sum(d),sum(u) FROM traffic WHERE t>=$l AND t<$h GROUP BY date(t,'unixepoch','localtime'),cast(strftime('%H',t,'unixepoch','localtime') as integer)<6,c",
            Slice.Week => "SELECT t,'XX','',sum(d),sum(u) FROM traffic WHERE t>=$l AND t<$h AND c NOT IN ('LAN','RU','??') GROUP BY t",
            _ => "SELECT * FROM traffic WHERE t>=$l AND t<$h"
        });
        c.Parameters.AddWithValue("$l", from);
        c.Parameters.AddWithValue("$h", until);
        cancel.ThrowIfCancellationRequested();
        using var registration = cancel.Register(() => SQLitePCL.raw.sqlite3_interrupt(db.Handle!));
        using var r = c.ExecuteReader();
        while (r.Read())
        {
            cancel.ThrowIfCancellationRequested();
            yield return new(new(r.GetInt64(0), r.GetString(1), r.GetString(2)), new(r.GetInt64(3), r.GetInt64(4)));
        }
    }

    public IEnumerable<string> KnownApps()
    {
        using var c = Cmd("SELECT DISTINCT a FROM traffic WHERE c!='LAN' AND a!='' LIMIT 10");
        using var r = c.ExecuteReader();
        while (r.Read()) yield return r.GetString(0);
    }

    public long Internet(long from, long until)
    {
        using var c = Cmd("SELECT coalesce(sum(d+u),0) FROM traffic WHERE t>=$l AND t<$h AND c!='LAN'");
        c.Parameters.AddWithValue("$l", from);
        c.Parameters.AddWithValue("$h", until);
        return (long)c.ExecuteScalar()!;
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

    public void Write(Dictionary<Key, Volume> batch, Dictionary<long, long> times, Dictionary<long, long[]>? peaks = null, Dictionary<PeakKey,long>? rates=null)
    {
        using var tx = db.BeginTransaction();
        using var c = Cmd("INSERT INTO traffic VALUES($t,$c,$a,$d,$u) ON CONFLICT DO UPDATE SET d=excluded.d,u=excluded.u");
        c.Transaction = tx;
        using var p = Cmd("INSERT OR REPLACE INTO peaks VALUES($t,$a,$b,$c,$d,$e)");
        using var h = Cmd("INSERT OR REPLACE INTO coverage VALUES($t,$n)");
        p.Transaction = h.Transaction = tx;
        // Reuse prepared statements and parameter objects within each flush.
        foreach (var column in new[] { "$t", "$c", "$a", "$d", "$u" })
            c.Parameters.Add(column, column is "$c" or "$a" ? SqliteType.Text : SqliteType.Integer);
        foreach (var column in new[] { "$t", "$a", "$b", "$c", "$d", "$e" })
            p.Parameters.Add(column, SqliteType.Integer);
        h.Parameters.Add("$t", SqliteType.Integer);
        h.Parameters.Add("$n", SqliteType.Integer);
        foreach (var (k, v) in batch)
        {
            c.Parameters[0].Value = k.T;
            c.Parameters[1].Value = k.Country;
            c.Parameters[2].Value = k.App;
            c.Parameters[3].Value = v.Down;
            c.Parameters[4].Value = v.Up;
            c.ExecuteNonQuery();
        }
        if (peaks != null)
            foreach (var (time, values) in peaks)
            {
                p.Parameters[0].Value = time;
                for (int i = 0; i < 5; i++) p.Parameters[i + 1].Value = values[i];
                p.ExecuteNonQuery();
            }
        foreach (var (time, seconds) in times)
        {
            h.Parameters[0].Value = time;
            h.Parameters[1].Value = seconds;
            h.ExecuteNonQuery();
        }
        SaveRates(tx,rates);
        tx.Commit();
    }

    public void Compact(int days, DateTime? day = null)
    {
        DateTime date = day ?? DateTime.Today;
        long cutoff = Unix(date.AddDays(-8));
        cutoff -= cutoff % 3600;
        long expire = days > 0 ? Unix(date.AddDays(-days)) : 0;
        using var tx = db.BeginTransaction();
        using var c = Cmd("""
 DELETE FROM traffic WHERE t<$expire;
 DELETE FROM coverage WHERE t<$expire;
 DELETE FROM entity_peaks WHERE t<$expire;
 DELETE FROM peaks WHERE t<$expire;
 CREATE TEMP TABLE hours AS SELECT t-t%3600 t,sum(n) n FROM coverage WHERE t>=$prev AND t<$cut GROUP BY 1;
 DELETE FROM coverage WHERE t>=$prev AND t<$cut;
 INSERT INTO coverage SELECT * FROM hours;
 DROP TABLE hours;
 CREATE TEMP TABLE old AS SELECT t-t%3600 t,c,a,sum(d) d,sum(u) u FROM traffic WHERE t>=$prev AND t<$cut GROUP BY 1,c,a;
 DELETE FROM traffic WHERE t>=$prev AND t<$cut;
 INSERT INTO traffic SELECT * FROM old;
 DROP TABLE old;
 INSERT OR REPLACE INTO maintenance VALUES(1,$cut);
 """);
        using var last = Cmd("SELECT cut FROM maintenance WHERE id=1");
        last.Transaction = c.Transaction = tx;
        c.Parameters.AddWithValue("$prev", last.ExecuteScalar() is long t ? Math.Min(t, cutoff) : 0L);
        c.Parameters.AddWithValue("$cut", cutoff);
        c.Parameters.AddWithValue("$expire", expire);
        c.ExecuteNonQuery();
        tx.Commit();
    }

    public void Reset()
    {
        using var tx = db.BeginTransaction();
        using var c = Cmd("DELETE FROM traffic;DELETE FROM coverage;DELETE FROM peaks;DELETE FROM maintenance;DELETE FROM entity_peaks;");
        c.Transaction = tx;
        c.ExecuteNonQuery();
        tx.Commit();
    }

    public void Dispose() => db.Dispose();
}

enum Slice { Raw, Pairs, Days, Shifts, Hours, FiveMinutes, Countries, Week }
