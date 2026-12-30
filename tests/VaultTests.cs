using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
namespace RTN;

static class VaultTests
{
    internal static void Run(Action<bool,string> check)
    {
        string prior=Home;
        Home=Path.Combine(prior,"vault");
        Directory.CreateDirectory(Home);
        const string password="test-only-secret-phrase";
        bool Plain(string file)=>File.ReadAllBytes(file).AsSpan().StartsWith("SQLite format 3"u8);
        try
        {
            var o=new Options{Limit=77,RecordSites=true};
            o.Save();
            new Journal{History=["test-event"]}.Save();
            new BureauState{LastLine="local-secret"}.Save();
            using(var db=new Store())db.Write(new(){[new(15,"US","test-app")]=new(70,23)},new(){[15]=45});
            SiteHistory.Prepare();
            var history=new SiteHistory("probe",true);
            history.Add(120,"example.org",new(9,8),"");
            history.Save();
            var backup=Store.Backup();
            var legacyCopy=FileAt("legacy-export.db");
            File.Copy(backup,legacyCopy);
            var main=FileAt("traffic.db");
            check(Plain(main)&&Plain(backup),"plain database fixture");
            var interrupted=Path.Combine(prior,"interrupted");
            try
            {
                VaultMigration.Change(Protection.Windows,"",i=>{
                    if(i!=2)return;
                    foreach(var file in Directory.EnumerateFiles(Home,"*",SearchOption.AllDirectories))
                    {
                        var dest=Path.Combine(interrupted,Path.GetRelativePath(Home,file));
                        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                        File.Copy(file,dest);
                    }
                    throw new IOException("rollback-test");
                });
            }
            catch(IOException e) when(e.Message=="rollback-test"){}
            check(Plain(main)&&Plain(FileAt("sites.db"))&&!File.Exists(Vault.PathName),"rollback between databases");
            var normal=Home;
            Home=interrupted;
            VaultMigration.Resume();
            VaultMigration.Resume();
            using(var db=new Store(true))check(db.Read().SumV().Total==93 && Plain(FileAt("sites.db")) &&
                !File.Exists(Vault.PathName),"restart after interrupted file swap");
            Home=normal;
            VaultMigration.Change(Protection.Windows,"");
            check(!Plain(main)&&!Plain(backup)&&!Plain(FileAt("sites.db")),"SQLCipher protects both ledgers and old backup");
            Vault.Set(Protection.Plain,null);
            Vault.Set(Protection.Windows,Vault.Unlock(File.ReadAllBytes(Vault.PathName),""));
            using(var db=new Store(true))check(db.Read().SumV().Total==93,"DPAPI reopen");
            check(new SiteHistory("probe",false).Read(0,200,true).Items.Single().Total.Total==17,"sites reopen");
            check(!File.ReadAllText(FileAt("bureau.json")).Contains("local-secret") &&
                Load<BureauState>("bureau.json").LastLine=="local-secret" && Load<Options>("settings.json").Limit==77,"encrypted JSON");
            Store.Restore(legacyCopy,null);
            using(var db=new Store(true))check(!Plain(main) && db.Read().SumV().Total==93,"legacy restore remains protected");
            var copy=Store.Backup();
            check(!Plain(copy),"encrypted manual backup");
            using(var db=new Store())db.Reset();
            Store.Restore(copy);
            using(var db=new Store(true))check(db.Read().SumV().Total==93,"encrypted restore");
            ProtectionFlow.ReplaceDescriptor(Protection.Password,Vault.Key!,password);
            Vault.Set(Protection.Password,Vault.Key);
            check(!Plain(main) && Vault.ReadMode(File.ReadAllBytes(Vault.PathName))==Protection.Password,"rewrap without recopying ledgers");
            var descriptor=File.ReadAllBytes(Vault.PathName);
            bool rejected=false;
            try{Vault.Unlock(descriptor,"incorrect");}catch(CryptographicException){rejected=true;}
            check(rejected,"incorrect password rejected");
            var recovery=Vault.Wrap(Vault.Key!,password,"recovery");
            Vault.Set(Protection.Plain,null);
            var recovered=Vault.Unwrap(recovery,password,"recovery");
            check(CryptographicOperations.FixedTimeEquals(recovered,Vault.Unlock(descriptor,password)),"password and recovery file");
            Vault.Set(Protection.Password,recovered);
            check(Load<Journal>("journal.json").History.Single()=="test-event","journal restored");
            var encryptedCopy=FileAt("exported.db");
            File.Copy(copy,encryptedCopy);
            var other=Path.Combine(Home,"other");
            Directory.CreateDirectory(other);
            var held=Home;
            Home=other;
            Vault.Set(Protection.Windows,RandomNumberGenerator.GetBytes(32));
            Store.Restore(copy,Vault.Unwrap(recovery,password,"recovery"));
            using(var db=new Store(true))check(!Plain(FileAt("traffic.db"))&&db.Read().SumV().Total==93,"foreign backup restored with new profile key");
            Home=held;
            Vault.Set(Protection.Password,Vault.Unlock(descriptor,password));
            var modified=File.ReadAllBytes(FileAt("settings.json"));
            modified[^1]^=1;
            bool failed=false;
            try{Vault.ConvertFile(modified,"settings.json",Vault.Key,false);}catch(CryptographicException){failed=true;}
            check(failed,"modified settings rejected");
            var portable=Vault.Key!.ToArray();
            VaultMigration.Change(Protection.Plain,"");
            Store.Restore(encryptedCopy,portable);
            CryptographicOperations.ZeroMemory(portable);
            using(var db=new Store(true))check(Plain(main)&&Plain(copy)&&db.Read().SumV().Total==93,"return to regular SQLite");
        }
        finally{Vault.Set(Protection.Plain,null);Home=prior;}
    }
}
