using Microsoft.Data.Sqlite;
using System.Security.Cryptography;

namespace RTN;

// Run only with the application mutex held and all clients and the engine stopped.
// Keep originals until every converted file has been independently reopened.
static class VaultMigration
{
    static readonly string[] Names=["traffic.db","sites.db","settings.json","journal.json","bureau.json","error.log"];
    static string Plan=>FileAt(".rtn-migration");
    static string Done=>Plan+".committed";
    static string Stage(string path)=>path+".rtn-new";
    static string Old(string path)=>path+".rtn-old";
    static IEnumerable<string> Files()
    {
        foreach(string name in Names)
        {
            if(File.Exists(FileAt(name)))yield return name;
            if(name.EndsWith(".json"))
                foreach(string file in Directory.EnumerateFiles(Home,name+"*.broken"))yield return Path.GetFileName(file);
            if(!name.EndsWith(".db") && File.Exists(FileAt(name+".tmp")))yield return name+".tmp";
        }
        var dir=FileAt("backups");
        if(Directory.Exists(dir))
            foreach(var path in Directory.EnumerateFiles(dir,"traffic-*.db"))
                yield return Path.Combine("backups",Path.GetFileName(path));
    }
    static string Resolve(string name)
    {
        if(!(Names.Contains(name) || name==Vault.Descriptor ||
            Names.Any(n=>name==n+".tmp" || n.EndsWith(".json") && name.StartsWith(n) && name.EndsWith(".broken")) ||
            Path.GetDirectoryName(name)=="backups" && Path.GetFileName(name).StartsWith("traffic-") && name.EndsWith(".db")))
            throw new InvalidDataException();
        var full=Path.GetFullPath(FileAt(name));
        var expected=Path.GetFullPath(Path.GetDirectoryName(name)=="backups"?FileAt("backups"):Home);
        if(Path.GetDirectoryName(full)!=expected || name.Contains(':') || name.Contains("..") ||
            File.GetAttributes(expected).HasFlag(FileAttributes.ReparsePoint))throw new InvalidDataException();
        return full;
    }
    sealed record Batch(string[] Files,bool HadDescriptor);

    internal static void Resume()
    {
        bool committed=File.Exists(Done);
        string state=committed?Done:Plan;
        if(!File.Exists(state))return;
        var batch=JsonSerializer.Deserialize<Batch>(File.ReadAllBytes(state))??throw new InvalidDataException();
        foreach(string name in batch.Files.Reverse())
        {
            var path=Resolve(name);
            if(committed)File.Delete(Old(path));
            else if(File.Exists(Old(path)))File.Move(Old(path),path,true);
            else if(name==Vault.Descriptor && !batch.HadDescriptor)File.Delete(path);
            File.Delete(Stage(path));
            if(name.EndsWith(".db"))
                foreach(string suffix in new[]{"-journal","-wal","-shm"})File.Delete(Stage(path)+suffix);
        }
        File.Delete(state);
    }

    static long Scalar(SqliteConnection db,string sql)
    {
        using var c=db.CreateCommand();c.CommandText=sql;
        return Convert.ToInt64(c.ExecuteScalar());
    }
    static Dictionary<string,long> Inspect(SqliteConnection db)
    {
        using var c=db.CreateCommand();
        c.CommandText="PRAGMA quick_check";
        if(c.ExecuteScalar() as string!="ok")throw new InvalidDataException("SQLite quick_check");
        c.CommandText="SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'";
        var tables=new List<string>();
        using(var reader=c.ExecuteReader())while(reader.Read())tables.Add(reader.GetString(0));
        var counts=new Dictionary<string,long>();
        foreach(var table in tables)
        {
            string quoted="\""+table.Replace("\"","\"\"")+"\"";
            counts[table]=Scalar(db,"SELECT COUNT(*) FROM "+quoted);
            if(table is "traffic" or "samples" or "service_log")
            {
                counts[table+".down"]=Scalar(db,"SELECT coalesce(sum(d),0) FROM "+quoted);
                counts[table+".up"]=Scalar(db,"SELECT coalesce(sum(u),0) FROM "+quoted);
            }
        }
        return counts;
    }
    static void ConvertDb(string path,byte[]? next,bool sites)
    {
        string dest=Stage(path);
        using(new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None)){}
        Dictionary<string,long> before;
        long version;
        using(var db=Vault.Open(path,SqliteOpenMode.ReadWrite,sites))
        {
            using var cmd=db.CreateCommand();
            cmd.CommandText="PRAGMA wal_checkpoint(TRUNCATE)";
            if(Convert.ToInt32(cmd.ExecuteScalar())!=0)throw new IOException("SQLite busy");
            cmd.CommandText="PRAGMA journal_mode=DELETE";
            if(cmd.ExecuteScalar() as string!="delete")throw new IOException("SQLite busy");
            before=Inspect(db);
            version=Scalar(db,"PRAGMA user_version");
            cmd.CommandText="ATTACH DATABASE $file AS converted KEY "+Vault.DbKey(next,sites);
            cmd.Parameters.AddWithValue("$file",dest);
            cmd.ExecuteNonQuery();
            cmd.Parameters.Clear();
            cmd.CommandText="SELECT sqlcipher_export('converted')";
            cmd.ExecuteScalar();
            cmd.CommandText=$"PRAGMA converted.user_version={version}; DETACH DATABASE converted";
            cmd.ExecuteNonQuery();
        }
        using var check=Vault.OpenWith(dest,SqliteOpenMode.ReadOnly,next,sites);
        var after=Inspect(check);
        if(Scalar(check,"PRAGMA user_version")!=version || before.Count!=after.Count ||
            before.Any(x=>!after.TryGetValue(x.Key,out var value)||value!=x.Value))
            throw new InvalidDataException("SQLite export");
    }

    static void WriteStage(string path,byte[] content)
    {
        using var output=new FileStream(Stage(path),FileMode.CreateNew,FileAccess.Write,FileShare.None);
        output.Write(content);
        output.Flush(true);
    }

    internal static void Change(Protection mode,string password,Action<int>? checkpoint=null)
    {
        Resume();
        byte[]? next=mode==Protection.Plain?null:Vault.Key?.ToArray()??RandomNumberGenerator.GetBytes(32);
        var batch=new Batch([..Files(),Vault.Descriptor],File.Exists(Vault.PathName));
        foreach(string name in batch.Files)
        {
            var path=Resolve(name);
            if(File.Exists(Old(path)) || File.Exists(Stage(path)) ||
                File.Exists(path) && File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))throw new IOException("Migration conflict");
        }
        using(var plan=new FileStream(Plan+".tmp",FileMode.Create,FileAccess.Write,FileShare.None))
        {
            JsonSerializer.Serialize(plan,batch);
            plan.Flush(true);
        }
        File.Move(Plan+".tmp",Plan);
        try
        {
            foreach(var name in batch.Files)
            {
                var path=Resolve(name);
                if(name==Vault.Descriptor)
                {
                    if(next==null)continue;
                    byte[] blob=Vault.Protect(mode,next,password);
                    WriteStage(path,blob);
                    byte[] verified=Vault.Unlock(File.ReadAllBytes(Stage(path)),password);
                    try{if(!CryptographicOperations.FixedTimeEquals(verified,next))throw new CryptographicException();}
                    finally{CryptographicOperations.ZeroMemory(verified);}
                }
                else if(name.EndsWith(".db"))ConvertDb(path,next,name=="sites.db");
                else
                {
                    var purpose=name.EndsWith(".tmp")?name[..^4]:name;
                    var plain=Vault.ConvertFile(File.ReadAllBytes(path),purpose,Vault.Key,false);
                    WriteStage(path,Vault.ConvertFile(plain,purpose,next,true));
                    if(!plain.AsSpan().SequenceEqual(Vault.ConvertFile(File.ReadAllBytes(Stage(path)),purpose,next,false)))
                        throw new InvalidDataException();
                }
            }
            int position=0;
            foreach(string name in batch.Files)
            {
                string path=Resolve(name);
                if(File.Exists(path))File.Move(path,Old(path));
                if(name!=Vault.Descriptor || next!=null)File.Move(Stage(path),path);
                checkpoint?.Invoke(++position);
            }
            File.Move(Plan,Done);
            Vault.Set(mode,next);
        }
        catch
        {
            if(next!=null)CryptographicOperations.ZeroMemory(next);
            Resume();throw;
        }
        Resume();
    }
}
