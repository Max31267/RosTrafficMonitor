namespace RTN;

partial class Shell
{
    internal static Options SeedProbe()
    {
        Home=Path.Combine(Path.GetTempPath(),"rtn-lifecycle-"+Guid.NewGuid());
        Directory.CreateDirectory(Home);
        using var store=new Store();
        var data=new Dictionary<Key,Volume>();
        long clock=Now-3600;
        for(int i=0;i<100000;i++)
            data[new(clock-i/50*60,i%2==0?"US":"RU","app"+(i%50)+".exe")]=new(1000,200);
        store.Write(data,new());
        var opt=new Options{Configured=true,Ids=["test-no-adapter"],Quiet=true,Offline=true,AutoUpdate=false,DataCache=true,RecordSites=true};
        opt.Save();
        return opt;
    }

    internal static async Task Replay(Engine core,int seconds)
    {
        var flow=new Flow(IPAddress.Loopback,5000,IPAddress.Parse("8.8.8.8"),443,6);
        for(int i=0;i<seconds*10;i++)
        {
            long now=Now;
            for(int j=0;j<100;j++)
                if(!core.Net.Enqueue(new(flow,true,1200,now,j==0?new("example.org"):null)))
                    throw new Exception("Replay queue full");
            await Task.Delay(100);
        }
        await Task.Delay(1500);
        core.Flush();
        long expected=120000000L+seconds*1200000L;
        var count=core.Current.Totals.All.Web.Total;
        long stored;
        using(var db=new Store(true))stored=db.Read().Web().SumV().Total;
        File.AppendAllText("lifecycle.log",$"total={count} stored={stored} expected={expected} lost={core.Net.Lost}\n");
        if(count!=expected || stored!=expected || core.Net.Lost!=0)throw new Exception("Replay mismatch");
    }

    internal static int LifecycleTest(bool extended)
    {
        try
        {
            var opt=SeedProbe();
            if(Environment.GetCommandLineArgs().Contains("--encrypted"))
            {
                VaultMigration.Change(Protection.Windows,"");
                Vault.Set(Protection.Plain,null);
                Vault.Set(Protection.Windows,Vault.Unlock(File.ReadAllBytes(Vault.PathName),""));
                ProtectionFlow.Verify(Vault.Key);
                opt=Load<Options>("settings.json");
                File.AppendAllText("lifecycle.log","protected profile reopened\n");
            }
            using var core=new Engine(opt);
            var session=core.Current.Session;
            int seconds=extended?600:90;
            var replay=Replay(core,seconds);
            void ShowProbe()
            {
                if(CollectorHost.Desktop(core,false,false,true)!=CollectorHost.ReturnToTray)
                    throw new Exception("UI failed to return to tray");
                if(core.Current.Session!=session)throw new Exception("session changed");
            }
            ShowProbe();
            File.AppendAllText("lifecycle.log","tray entered\n");
            var service=new NotificationService();
            using var process=Process.GetCurrentProcess();
            var timer=Stopwatch.StartNew();
            var cpu=process.TotalProcessorTime;
            ColdTray.Run(opt,core,service,false,()=>{
                process.Refresh();
                var cpuPercent=100*(process.TotalProcessorTime-cpu).TotalSeconds/Math.Max(.001,timer.Elapsed.TotalSeconds)/Environment.ProcessorCount;
                if((int)timer.Elapsed.TotalSeconds%10==0)
                    File.AppendAllText("lifecycle.log",$"tray {timer.Elapsed.TotalSeconds:F0}s WS {process.WorkingSet64/1048576d:F1} MiB private {process.PrivateMemorySize64/1048576d:F1} MiB CPU {cpuPercent:F3}%\n");
                return replay.IsCompleted;
            });
            replay.GetAwaiter().GetResult();
            var journal=Load<Journal>("journal.json");
            if(!journal.Won.ContainsKey(0) || journal.History.Count==0)throw new Exception("tray notification");
            File.AppendAllText("lifecycle.log","tray journal OK\n");
            if(core.ReadSites(0,Now+60,true).Items.Sum(x=>x.Total.Total)!=seconds*1200000L)
                throw new InvalidDataException("site total");
            ShowProbe();
            File.AppendAllText("lifecycle.log","reopen OK\n");
            return 0;
        }
        catch(Exception ex){File.AppendAllText("lifecycle.log",ex.ToString());return 1;}
    }

    internal static int TransitionTest()
    {
        try
        {
            var opt=SeedProbe();
            if(Environment.GetCommandLineArgs().Contains("--encrypted"))
            {
                VaultMigration.Change(Protection.Windows,"");
                Vault.Set(Protection.Plain,null);
                Vault.Set(Protection.Windows,Vault.Unlock(File.ReadAllBytes(Vault.PathName),""));
                ProtectionFlow.Verify(Vault.Key);
                opt=Load<Options>("settings.json");
                File.AppendAllText("lifecycle.log","protected profile reopened\n");
            }
            using var core=new Engine(opt);
            var session=core.Current.Session;
            var flow=new Flow(IPAddress.Loopback,5000,IPAddress.Parse("8.8.8.8"),443,6);
            core.Net.Enqueue(new(flow,true,9500,Now,new("example.org")));
            for(int i=0;i<3;i++)
            {
                var messages=new NotificationService();
                ColdTray.Run(opt,core,messages,false,()=>true);
                bool widget=i==1;
                int result=CollectorHost.Desktop(core,widget,false,true);
                if(result!=CollectorHost.ReturnToTray || core.Current.Session!=session)
                    throw new Exception($"transition {i} exit={result}");
                if(core.Current.Totals.All.Web.Total!=120009500 || core.Current.Totals.All.Web.Down!=100009500)
                    throw new Exception("inconsistent totals");
                File.AppendAllText("lifecycle.log",$"cycle {i} widget={widget} OK\n");
            }
            return 0;
        }
        catch(Exception ex){File.AppendAllText("lifecycle.log",ex.ToString());return 1;}
    }

    internal async void ExerciseWidget()
    {
        await Task.Delay(1800);
        if(widget==null || IsVisible || engine.Current.Totals.All.Web.Total!=120009500)
            throw new Exception("widget-only snapshot");
        ToggleWidget();
    }

    internal async Task ExerciseWindow()
    {
        if(engine is WindowCollector { LastView:{Page:>=0} previous } && previous.Page!=page)
            throw new Exception("page restore");
        foreach(int i in new[]{0,1,2,3,6,11,7,0})
        {
            Go(i);
            await Task.Delay(420);
        }
        var data=await Task.Run(()=>engine.ReadSites(0,Now+60,true));
        if(data.Items.Length==0 || data.Items.Sum(x=>x.Total.Total)<=0)throw new Exception("site RPC");
        if(engine is WindowCollector remote)
        {
            remote.Poll();
            if(!remote.TryWindow(out var hot) || hot.Cut<=0)throw new Exception("window RPC");
            engine.Flush();
        }
        var ledger=vm.S.Totals;
        if(ledger.Past.Length==0 || ledger.Past.Any(x=>x.Key==default) ||
           ledger.Past.Sum(x=>x.Value.Abroad.Total)+ledger.Today.Abroad.Total!=ledger.All.Abroad.Total)
            throw new Exception("incomplete daily history in desktop");
        File.AppendAllText("lifecycle.log","daily history matches all-time foreign traffic\n");
        if(vm.S.Totals.All.Web.Total<120000000 || vm.S.Session==0)throw new Exception("snapshot");
        Go(6);
        ToggleWidget();
        await Task.Delay(1250);
        Hide();
        await Task.Delay(1500);
        if(widget==null || IsVisible)throw new Exception("widget lifetime");
        ToggleWidget();
        File.AppendAllText("lifecycle.log","hidden\n");
    }
}
