using Microsoft.Data.Sqlite;

namespace RTN;

// Kept outside traffic.db so general exports/backups never include service names.
sealed class SiteHistory
{
    internal record struct Sample(long First,long Last,Volume Bytes,long Peak,string Cdn);
    internal readonly Dictionary<(string Name,long Minute),Sample> Pending=new();
    internal double Seconds;
    internal long Start;
    internal static long Month(long time)
    {
        var date=Local(time);
        return Unix(new DateTime(date.Year,date.Month,1));
    }
    static string PathName=>FileAt("sites.db");
    static SqliteConnection Open()
    {
        var db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=PathName,Pooling=false}.ToString());
        db.Open();
        return db;
    }
    public static void Delete()
    {
        foreach(string ext in new[]{"","-journal","-wal","-shm"}) File.Delete(PathName+ext);
    }
    public void Load(SiteMeter meter,long time)
    {
        Start=Month(time);
        using var db=Open();
        using var cmd=db.CreateCommand();
        cmd.CommandText="""
            PRAGMA secure_delete=ON;
            CREATE TABLE IF NOT EXISTS samples(name TEXT,m INTEGER,f INTEGER,l INTEGER,d INTEGER,u INTEGER,p INTEGER,c TEXT,PRIMARY KEY(name,m)) WITHOUT ROWID;
            CREATE INDEX IF NOT EXISTS by_minute ON samples(m);
            CREATE TABLE IF NOT EXISTS duration(month INTEGER PRIMARY KEY,sec REAL);
            DELETE FROM samples WHERE m<$s;
            DELETE FROM duration WHERE month<>$s;
            """;
        cmd.Parameters.AddWithValue("$s",Start);
        cmd.ExecuteNonQuery();
        cmd.CommandText="SELECT sec FROM duration WHERE month=$s";
        Seconds=Convert.ToDouble(cmd.ExecuteScalar()??0);
        cmd.CommandText="SELECT name,sum(d),sum(u),max(p),group_concat(distinct c) FROM samples WHERE m>=$s GROUP BY name";
        using var rows=cmd.ExecuteReader();
        while(rows.Read())meter.Restore(rows.GetString(0),new(rows.GetInt64(1),rows.GetInt64(2)),rows.GetInt64(3),rows.GetString(4),Seconds);
    }
    public void Add(long time,string name,Volume bytes,string? cdn)
    {
        var key=(name,time-time%60);
        var s=Pending.GetValueOrDefault(key);
        if(s.First==0 || time<s.First)s.First=time;
        s.Last=Math.Max(time,s.Last);
        s.Bytes+=bytes;
        s.Cdn=string.IsNullOrEmpty(cdn)?s.Cdn??"":cdn;
        Pending[key]=s;
    }
    public void Save()
    {
        using var db=Open();
        using var tx=db.BeginTransaction();
        using var cmd=db.CreateCommand();
        cmd.Transaction=tx;
        cmd.CommandText="""
            PRAGMA secure_delete=ON;
            DELETE FROM samples WHERE m<$s;
            DELETE FROM duration;
            INSERT INTO duration VALUES($s,$sec);
            """;
        cmd.Parameters.AddWithValue("$s",Start);
        cmd.Parameters.AddWithValue("$sec",Seconds);
        cmd.ExecuteNonQuery();
        cmd.CommandText="""
            INSERT INTO samples VALUES($n,$m,$f,$l,$d,$u,$p,$c)
            ON CONFLICT(name,m) DO UPDATE SET f=min(f,excluded.f),l=max(l,excluded.l),
            d=d+excluded.d,u=u+excluded.u,p=max(p,excluded.p),c=CASE WHEN excluded.c='' THEN c ELSE excluded.c END
            """;
        cmd.Parameters.Clear();
        foreach(var id in new[]{"$n","$m","$f","$l","$d","$u","$p","$c"})cmd.Parameters.AddWithValue(id,DBNull.Value);
        foreach(var ((name,minute),s) in Pending)
        {
            cmd.Parameters[0].Value=name;cmd.Parameters[1].Value=minute;
            cmd.Parameters[2].Value=s.First;cmd.Parameters[3].Value=s.Last;
            cmd.Parameters[4].Value=s.Bytes.Down;cmd.Parameters[5].Value=s.Bytes.Up;
            cmd.Parameters[6].Value=s.Peak;cmd.Parameters[7].Value=s.Cdn;
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }
    public static List<Sample> Read(string name,long start)
    {
        List<Sample> result=[];
        if(!File.Exists(PathName))return result;
        using var db=Open();
        using var cmd=db.CreateCommand();
        cmd.CommandText="SELECT f,l,d,u,p,c FROM samples WHERE name=$n AND m>=$s ORDER BY m DESC";
        cmd.Parameters.AddWithValue("$n",name);
        cmd.Parameters.AddWithValue("$s",start);
        using var rows=cmd.ExecuteReader();
        while(rows.Read())result.Add(new(rows.GetInt64(0),rows.GetInt64(1),new(rows.GetInt64(2),rows.GetInt64(3)),rows.GetInt64(4),rows.GetString(5)));
        return result;
    }
}
