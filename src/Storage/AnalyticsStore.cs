using Microsoft.Data.Sqlite;
namespace RTN;

readonly record struct PeakKey(long Time, int Kind, string Name);
static class EntityRates
{
    // One sum for each entity per sampling window, before taking maxima.
    public static void Collect(Row[] live, long time, Dictionary<PeakKey, long> peaks)
    {
        if (live.Length == 0) return;
        Dictionary<PeakKey, long> rates = new();
        foreach (var r in live)
        {
            if (r.Cat == 3) continue;
            var app = new PeakKey(time, 1, r.K.App);
            var country = new PeakKey(time, 2, r.K.Country);
            rates[app] = rates.GetValueOrDefault(app) + r.V.Total;
            rates[country] = rates.GetValueOrDefault(country) + r.V.Total;
        }
        foreach (var (k, v) in rates) peaks[k] = Math.Max(peaks.GetValueOrDefault(k), v);
    }
}

sealed partial class Store
{
    static SqliteConnection Open(string path, SqliteOpenMode mode)
    {
        var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = mode, Pooling = false }.ToString());
        c.Open();
        return c;
    }

    static int Validate(SqliteConnection source)
    {
        using var c = source.CreateCommand();
        c.CommandText = "PRAGMA quick_check";
        if ((string?)c.ExecuteScalar() != "ok") throw new InvalidDataException("SQLite quick_check");
        c.CommandText = "SELECT t,c,a,d,u FROM traffic LIMIT 0;SELECT t,n FROM coverage LIMIT 0;SELECT t,web FROM peaks LIMIT 0";
        c.ExecuteNonQuery();
        c.CommandText = "PRAGMA user_version";
        int version = Convert.ToInt32(c.ExecuteScalar());
        if (version > 1) throw new InvalidDataException("База создана более новой версией РТН.");
        if (version == 1)
        {
            c.CommandText = "SELECT t,kind,name,rate FROM entity_peaks LIMIT 0";
            c.ExecuteNonQuery();
        }
        return version;
    }

    static string Backup(SqliteConnection source, string reason)
    {
        string dir = FileAt("backups");
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, $"traffic-{reason}-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..16]}.db");
        using (var target = Open(file, SqliteOpenMode.ReadWriteCreate))
        {
            source.BackupDatabase(target);
            Validate(target);
        }
        return file;
    }

    public static string Backup()
    {
        using var source = Open(FileAt("traffic.db"), SqliteOpenMode.ReadOnly);
        return Backup(source, "manual");
    }

    public static void Restore(string file)
    {
        if (Path.GetFullPath(file).Equals(Path.GetFullPath(FileAt("traffic.db")), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Выберите резервную копию.");
        using var source = Open(file, SqliteOpenMode.ReadOnly);
        Validate(source);
        using var target = Open(FileAt("traffic.db"), SqliteOpenMode.ReadWriteCreate);
        using var check = target.CreateCommand();
        check.CommandText = "SELECT count(*) FROM sqlite_master WHERE name='traffic'";
        if (Convert.ToInt32(check.ExecuteScalar()) > 0) Backup(target, "before-restore");
        source.BackupDatabase(target);
        Validate(target);
    }

    void Migrate()
    {
        using var check = Cmd("PRAGMA user_version");
        long version = (long)check.ExecuteScalar()!;
        if (version == 1) return;
        if (version != 0) throw new InvalidDataException("Неподдерживаемая версия базы");
        using var exists = Cmd("SELECT EXISTS(SELECT 1 FROM traffic UNION ALL SELECT 1 FROM coverage UNION ALL SELECT 1 FROM peaks)");
        if ((long)exists.ExecuteScalar()! != 0) Backup(db, "before-012");
        using var tx = db.BeginTransaction();
        using var c = Cmd("""
        CREATE TABLE entity_peaks(t INTEGER,kind INTEGER,name TEXT,rate INTEGER,PRIMARY KEY(t,kind,name)) WITHOUT ROWID;
        PRAGMA user_version=1;
        """);
        c.Transaction = tx; c.ExecuteNonQuery(); tx.Commit();
    }

    public Dictionary<string, long> Rates(int kind, long from, long until, CancellationToken cancel = default)
    {
        Dictionary<string, long> result = new();
        if (kind is not (1 or 2) || from >= until) return result;
        using var c = Cmd("SELECT name,max(rate) FROM entity_peaks WHERE kind=$k AND t>=$a AND t<$b GROUP BY name");
        c.Parameters.AddWithValue("$k", kind);
        c.Parameters.AddWithValue("$a", from);
        c.Parameters.AddWithValue("$b", until);
        using var registration = cancel.Register(() => SQLitePCL.raw.sqlite3_interrupt(db.Handle!));
        using var r = c.ExecuteReader();
        while (r.Read()) { cancel.ThrowIfCancellationRequested(); result[r.GetString(0)] = r.GetInt64(1); }
        return result;
    }

    void SaveRates(SqliteTransaction tx, Dictionary<PeakKey, long>? rates)
    {
        if (rates == null || rates.Count == 0) return;
        using var cmd = Cmd("INSERT INTO entity_peaks VALUES($t,$k,$n,$v) ON CONFLICT DO UPDATE SET rate=max(rate,excluded.rate)");
        cmd.Transaction = tx;
        var t = cmd.Parameters.Add("$t", SqliteType.Integer);
        var k = cmd.Parameters.Add("$k", SqliteType.Integer);
        var n = cmd.Parameters.Add("$n", SqliteType.Text);
        var v = cmd.Parameters.Add("$v", SqliteType.Integer);
        foreach (var (key, value) in rates)
        {
            t.Value = key.Time; k.Value = key.Kind; n.Value = key.Name; v.Value = value;
            cmd.ExecuteNonQuery();
        }
    }
}
