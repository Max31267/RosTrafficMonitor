namespace RTN;

// One owner for capture, session timestamps, WAL writes and the application mutex.
// The short-lived desktop takes over the tray icon while it is running.
static class CollectorHost
{
    internal const int ReturnToTray=42;
    static ViewLocation? location;
    static NotificationProgress progress=new(true,0,"");
    internal static int OwnerPid=Environment.ProcessId;

    internal static int Run(Options options,Engine engine,TrayAction next,NotificationProgress state)
    {
        progress=state;
        bool startup=true;
        while(true)
        {
            if(next==TrayAction.Widget && !options.Configured)next=TrayAction.Open;
            int code=Desktop(engine, next==TrayAction.Widget, startup && !ColdTray.CheckedAtStartup);
            startup=false;
            if(code==0 || code is >=ProtectionFlow.ChangeBase and <=ProtectionFlow.ChangeBase+2)return code;
            options=Load<Options>("settings.json");
            engine.ApplySettings(options);
            if(code!=ReturnToTray && !options.Configured)return 1;
            var service=new NotificationService{Progress=progress};
            next=ColdTray.Run(options,engine,service,false);
            service.Office.Flush();
            progress=service.Progress;
            if(next==TrayAction.Exit)return 0;
        }
    }

    internal static int Desktop(Engine core,bool widget,bool startup,bool test=false)
    {
        var info=new ProcessStartInfo(Environment.ProcessPath!)
        {
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true
        };
        info.ArgumentList.Add("--ui-peer");
        info.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
        if(widget)info.ArgumentList.Add("--widget");
        if(startup)info.ArgumentList.Add("--startup");
        if(test)info.ArgumentList.Add("--probe");
        using var child=Process.Start(info)??throw new IOException("Не удалось открыть интерфейс РТН");
        var link=new CollectorLink(child.StandardOutput.BaseStream,child.StandardInput.BaseStream);
        Task? geo=null;
        Task<SiteHistory.Result>? sites=null;
        CancellationTokenSource? query=null;
        long requestId=0;
        void CancelSites()
        {
            query?.Cancel();
            query?.Dispose();
            query=null;
            sites=null;
        }
        object Execute(Command c)
        {
            switch(c.Op)
            {
                case "hello": return Home;
                case "location":return location??new ViewLocation(-1,0,default,default,0,2,DateTime.Today);
                case "notifications":return progress;
                case "returnState":location=c.View;progress=new(c.Flag,c.Kind,c.Name??"");break;
                case "poll":return core.UpdateForWindow(c);
                case "window":
                    var all=core.Window();return new WindowRows(all.Cut,all.Rows);
                case "tryWindow":return core.TryWindow(out var w)?new WindowRows(w.Cut,w.Rows):new WindowRows(-1,[]);
                case "rates":
                    var rates=new Dictionary<string,long>();
                    core.MergeRates(rates,c.Kind,c.From,c.Until);return rates;
                case "series":return core.SiteSeries(c.Name!);
                case "sites":
                    CancelSites();
                    query=new CancellationTokenSource();
                    var token=query.Token;
                    sites=Task.Run(()=>core.ReadSites(c.From,c.Until,c.Flag,c.Name,token),token);
                    _=sites.ContinueWith(t=>{_=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
                    return ++requestId;
                case "cancelSites":
                    if(requestId==c.From)CancelSites();
                    break;
                case "readSites":
                    if(c.From!=requestId || sites==null)return new SiteReply(false,null);
                    if(!sites.IsCompleted)return new SiteReply(true,null);
                    try{return new SiteReply(false,sites.GetAwaiter().GetResult());}
                    finally{CancelSites();}
                case "pause":core.Pause(c.Flag);break;
                case "restart":core.Restart();break;
                case "flush":core.Flush();break;
                case "clearSites":core.ClearSites();break;
                case "recordSites":core.SiteMode(c.Flag);break;
                case "reset":core.Reset(c.Flag);break;
                case "settings":core.ApplySettings(Load<Options>("settings.json"));break;
                case "clearRequests":RequestLog.Clear();break;
                case "geo":
                    if(geo is {IsCompleted:false})throw new InvalidOperationException("Обновление уже выполняется");
                    geo=core.InstallRequested(c.Name);break;
                case "geoReady":
                    if(geo is not {IsCompleted:true})return false;
                    geo.GetAwaiter().GetResult();break;
                default:throw new InvalidDataException("Неизвестная команда интерфейса");
            }
            return true;
        }
        try{Vault.Send(child.StandardInput.BaseStream);link.Serve(Execute);}
        catch(IOException e){core.Error="Интерфейс · "+e.GetType().Name;}
        finally
        {
            CancelSites();
            core.Sites.Visible=false;
            child.StandardInput.Close();
            child.StandardOutput.Close();
        }
        child.WaitForExit();

        if(child.ExitCode==ReturnToTray)
        {
            try{core.Flush();}
            catch(Exception e){core.WriteError="Сохранение · "+e.GetType().Name;}
            core.ReleaseDesktop();
        }
        return child.ExitCode;
    }

    internal static int Peer(string[] args)
    {
        if(args.Length<2 || !int.TryParse(args[1],out OwnerPid) || !Console.IsInputRedirected || !Console.IsOutputRedirected)return 1;
        using var owner=Process.GetProcessById(OwnerPid);
        if(!string.Equals(owner.MainModule?.FileName,Environment.ProcessPath,StringComparison.OrdinalIgnoreCase))return 1;
        owner.Exited+=(_,_)=>Environment.Exit(1);
        owner.EnableRaisingEvents=true;
        var input=Console.OpenStandardInput();
        Vault.Receive(input);
        var link=new CollectorLink(input,Console.OpenStandardOutput());
        Home=link.Ask<string>(new("hello"));
        CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo(File.Exists(Path.Combine(AppContext.BaseDirectory,"en.json"))
            && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="en"?"en-US":"ru-RU");
        var options=Load<Options>("settings.json");
        var remote=new WindowCollector(link,options){LastView=link.Ask<ViewLocation>(new("location"))};
        bool test=args.Contains("--probe");
        var service=new NotificationService{Progress=link.Ask<NotificationProgress>(new("notifications"))};
        return Program.RunWindow(options,remote,service,test,args.Contains("--widget"),args.Contains("--startup"),test);
    }
}
