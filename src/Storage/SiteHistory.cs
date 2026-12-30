using Microsoft.Data.Sqlite;

namespace RTN;

// The 0.15.0 samples/duration tables remain readable. A separate key space
// for new writes keeps two launches in the same minute distinguishable.
sealed class SiteHistory
{
    internal record struct Sample(long First,long Last,Volume Bytes,long Peak,string Cdn,bool Partial=false);
    internal readonly Dictionary<(string Name,long Minute,bool Partial),Sample> Pending=new();
    internal readonly Dictionary<long,double> Coverage=new();
    internal readonly string Run;
    internal bool Recording;
    internal SiteHistory(string run,bool recording){Run=run;Recording=recording;}
    static string PathName=>FileAt("sites.db");
    static SqliteConnection Open(bool write)
    {
        var db=new SqliteConnection(new SqliteConnectionStringBuilder{
            DataSource=PathName,Pooling=false,Mode=write?SqliteOpenMode.ReadWriteCreate:SqliteOpenMode.ReadOnly
        }.ToString());
        db.Open();
        return db;
    }
    public static void Delete()
    {
        foreach(string ext in new[]{"","-journal","-wal","-shm"}) File.Delete(PathName+ext);
    }
    internal static void Prepare()
    {
        using var db=Open(true);
        using var tx=db.BeginTransaction();
        using var cmd=db.CreateCommand();
        cmd.Transaction=tx;
        cmd.CommandText="""
            CREATE TABLE IF NOT EXISTS samples(name TEXT,m INTEGER,f INTEGER,l INTEGER,d INTEGER,u INTEGER,p INTEGER,c TEXT,PRIMARY KEY(name,m)) WITHOUT ROWID;
            CREATE TABLE IF NOT EXISTS duration(month INTEGER PRIMARY KEY,sec REAL);
            CREATE TABLE IF NOT EXISTS service_log(run TEXT,name TEXT,m INTEGER,partial INTEGER,f INTEGER,l INTEGER,d INTEGER,u INTEGER,p INTEGER,c TEXT,PRIMARY KEY(run,name,m,partial)) WITHOUT ROWID;
            CREATE INDEX IF NOT EXISTS service_time ON service_log(m);
            CREATE INDEX IF NOT EXISTS service_name ON service_log(name,m);
            CREATE TABLE IF NOT EXISTS service_time_log(run TEXT,m INTEGER,sec REAL,PRIMARY KEY(run,m)) WITHOUT ROWID;
            """;
        cmd.ExecuteNonQuery();
        tx.Commit();
    }
    // Only scheduled maintenance may expire records. All display queries open read-only.
    internal static void Expire(int days,DateTime today)
    {
        if(days<=0 || !File.Exists(PathName))return;
        using var db=Open(true);
        using var tx=db.BeginTransaction();
        using var cmd=db.CreateCommand();
        cmd.Transaction=tx;
        cmd.CommandText="""
            DELETE FROM samples WHERE l<$cut;
            DELETE FROM service_log WHERE l<$cut;
            DELETE FROM service_time_log WHERE m<$cut;
            DELETE FROM duration WHERE month<$old;
            """;
        cmd.Parameters.AddWithValue("$cut",Unix(today.Date.AddDays(-days)));
        cmd.Parameters.AddWithValue("$old",Unix(today.Date.AddDays(-days-31)));
        cmd.ExecuteNonQuery();
        tx.Commit();
    }
    public void Add(long time,string name,Volume bytes,string? cdn)
    {
        // Unsaved samples are minute totals only. Never infer individual requests.
        var key=(name,time-time%60,!Recording);
        var s=Pending.GetValueOrDefault(key);
        if(s.First==0 || time<s.First)s.First=time;
        s.Last=Math.Max(time,s.Last);
        s.Bytes+=bytes;
        s.Partial=!Recording;
        s.Cdn=string.IsNullOrEmpty(cdn)?s.Cdn??"":cdn;
        Pending[key]=s;
    }
    // Bound the cost of long memory-only sessions. All selectable ranges older
    // than the last hour use local calendar days. Never coarsen saved samples.
    public void FoldVolatile(long now)
    {
        if(Recording)return;
        long before=now-7200;
        foreach(var (key,s) in Pending.Where(x=>x.Key.Partial && x.Key.Minute<before).ToArray())
        {
            long day=Unix(Local(key.Minute).Date);
            var target=(key.Name,day,true);
            if(key==target)continue;
            if(Pending.TryGetValue(target,out var old))
                Pending[target]=old with{First=Math.Min(old.First,s.First),Last=Math.Max(old.Last,s.Last),
                    Bytes=old.Bytes+s.Bytes,Peak=Math.Max(old.Peak,s.Peak),Cdn=s.Cdn==""?old.Cdn:s.Cdn};
            else Pending[target]=s;
            Pending.Remove(key);
        }
        foreach(var (minute,value) in Coverage.Where(x=>x.Key<before).ToArray())
        {
            long day=Unix(Local(minute).Date);
            if(day==minute)continue;
            Coverage[day]=Coverage.GetValueOrDefault(day)+value;
            Coverage.Remove(minute);
        }
    }

    public void Save()
    {
        if(!Recording || Pending.Count+Coverage.Count==0)return;
        using var db=Open(true);
        using var tx=db.BeginTransaction();
        using var cmd=db.CreateCommand();
        cmd.Transaction=tx;
        cmd.CommandText="""
            INSERT INTO service_log VALUES($run,$n,$m,$a,$f,$l,$d,$u,$p,$c)
            ON CONFLICT(run,name,m,partial) DO UPDATE SET f=min(f,excluded.f),l=max(l,excluded.l),
            d=d+excluded.d,u=u+excluded.u,p=max(p,excluded.p),c=CASE WHEN excluded.c='' THEN c ELSE excluded.c END
            """;
        cmd.Parameters.AddWithValue("$run",Run);
        foreach(var id in new[]{"$n","$m","$a","$f","$l","$d","$u","$p","$c"})cmd.Parameters.AddWithValue(id,DBNull.Value);
        foreach(var ((name,minute,partial),s) in Pending)
        {
            cmd.Parameters[1].Value=name;cmd.Parameters[2].Value=minute;cmd.Parameters[3].Value=partial?1:0;
            cmd.Parameters[4].Value=s.First;cmd.Parameters[5].Value=s.Last;
            cmd.Parameters[6].Value=s.Bytes.Down;cmd.Parameters[7].Value=s.Bytes.Up;
            cmd.Parameters[8].Value=s.Peak;cmd.Parameters[9].Value=s.Cdn;
            cmd.ExecuteNonQuery();
        }
        cmd.Parameters.Clear();
        cmd.CommandText="INSERT INTO service_time_log VALUES($r,$m,$s) ON CONFLICT(run,m) DO UPDATE SET sec=sec+excluded.sec";
        cmd.Parameters.AddWithValue("$r",Run);
        var m=cmd.Parameters.Add("$m",SqliteType.Integer);
        var seconds=cmd.Parameters.Add("$s",SqliteType.Real);
        foreach(var (time,value) in Coverage){m.Value=time;seconds.Value=value;cmd.ExecuteNonQuery();}
        tx.Commit();
    }

    internal record Result(SiteMeter.Item[] Items,List<Sample> Activity,bool Partial,double Seconds);
    internal Result Read(long from,long until,bool session,string? detail=null,CancellationToken cancel=default)
    {
        var totals=new Dictionary<string,(Volume bytes,long peak,HashSet<string> providers)>();
        List<Sample> events=[];
        bool partial=false,legacy=false;
        double seconds=0;
        void Include(string name,Sample row)
        {
            if(detail!=null && name!=detail)return;
            partial|=row.Partial;
            if(detail!=null)events.Add(row);
            var (bytes,peak,providers)=totals.GetValueOrDefault(name);
            providers??=new();
            if(row.Cdn.Length!=0)providers.UnionWith(row.Cdn.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries));
            totals[name]=(bytes+row.Bytes,Math.Max(peak,row.Peak),providers);
        }
        if(File.Exists(PathName))
        {
            cancel.ThrowIfCancellationRequested();
            using var db=Open(false);
            using var registration=cancel.Register(()=>SQLitePCL.raw.sqlite3_interrupt(db.Handle!));
            using var cmd=db.CreateCommand();
            cmd.Parameters.AddWithValue("$a",from);
            cmd.Parameters.AddWithValue("$b",until);
            cmd.Parameters.AddWithValue("$r",Run);
            cmd.Parameters.AddWithValue("$name",detail??"");
            var period="m>=$a AND m<$b"+(session?" AND run=$r":"");
            cmd.CommandText="SELECT sum(sec) FROM service_time_log WHERE "+period;
            if(cmd.ExecuteScalar() is double duration)seconds=duration;
            void Query(bool old)
            {
                var filter=period+(detail==null?"":" AND name=$name");
                var table=old?"samples":"service_log";
                var marker=old?"0":"partial";
                cmd.CommandText=detail==null
                    ? $"SELECT name,min(f),max(l),sum(d),sum(u),max(p),group_concat(distinct c),max({marker}) FROM {table} WHERE {filter} GROUP BY name"
                    : $"SELECT name,f,l,d,u,p,c,{marker} FROM {table} WHERE {filter}";
                using var rows=cmd.ExecuteReader();
                while(rows.Read())
                {
                    cancel.ThrowIfCancellationRequested();
                    legacy|=old;
                    Include(rows.GetString(0),new(rows.GetInt64(1),rows.GetInt64(2),new(rows.GetInt64(3),rows.GetInt64(4)),
                        rows.GetInt64(5),rows.GetString(6),rows.GetInt64(7)!=0));
                }
            }
            if(!session)
            {
                Query(true);
                // 0.15.0 only recorded one duration per month. Use it when the
                // entire legacy period is requested, never prorate a partial month.
                if(legacy)
                {
                    cmd.CommandText="SELECT month,sec FROM duration ORDER BY month";
                    using var oldTimes=cmd.ExecuteReader();
                    bool complete=true,found=false;
                    while(oldTimes.Read())
                    {
                        long start=oldTimes.GetInt64(0);
                        long end=Unix(Local(start).AddMonths(1));
                        if(start>=until || end<=from)continue;
                        if(start<from || Math.Min(end,Now)>until){complete=false;break;}
                        found=true;
                        seconds+=oldTimes.GetDouble(1);
                    }
                    legacy=!complete || !found;
                }
            }
            Query(false);
        }
        foreach(var (minute,value) in Coverage)
            if(minute>=from && minute<until)seconds+=value;
        foreach(var ((name,minute,_),row) in Pending)
            if(minute>=from && minute<until)Include(name,row);
        events.Sort((x,y)=>y.First.CompareTo(x.First));
        return new(totals.Select(pair=>new SiteMeter.Item(pair.Key,string.Join(", ",pair.Value.providers),
            pair.Value.bytes,default,pair.Value.peak,legacy||seconds<=0?-1:pair.Value.bytes.PerSecond(seconds).Total)).ToArray(),events,partial,legacy?-1:seconds);
    }
}
