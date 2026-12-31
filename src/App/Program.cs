namespace RTN;

static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if(args.FirstOrDefault()=="--ui-peer")
        {
            try{return CollectorHost.Peer(args);}
            catch(Exception e)
            {
                if(args.Contains("--probe"))File.AppendAllText("lifecycle.log",e.ToString());
                else if(Vault.Key!=null || !File.Exists(Vault.PathName))Vault.Log(e);
                return 1;
            }
        }
        if(args.Contains("--lifecycle-test"))return Shell.LifecycleTest(args.Contains("--long"));
        if(args.Contains("--transition-test"))return Shell.TransitionTest();
        if (args.Contains("--layout-test"))return Shell.LayoutTest(args);
        if (args.Contains("--check"))
            return Check.Run();
        if (args.Contains("--test"))
            return Tests.Run();
        if (args.Contains("--benchmark"))
            return MaintenanceBench.Run();
        if(args.Length==3 && args[0]=="--restore-after" && int.TryParse(args[1],out var pid)){
            try{using var prior=Process.GetProcessById(pid); if(!prior.WaitForExit(30000))return 1;}catch(ArgumentException){}
            args=["--restore-backup",args[2]];
        }
        using var mutex = new Mutex(true, args.Contains("--smoke") ? @"Local\RosTrafficMonitor.Smoke" : @"Local\RosTrafficMonitor.Main", out bool first);
        if (!first)
            return 0;
        bool smoke = args.Contains("--smoke");
        if (smoke)
            Home = Path.Combine(Path.GetTempPath(), "rtn-smoke-" + Guid.NewGuid());
        Directory.CreateDirectory(Home);
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(File.Exists(Path.Combine(AppContext.BaseDirectory, "en.json")) && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "en" ? "en-US" : "ru-RU");
            if(!ProtectionFlow.Start())return 0;
            if(args.Length==2 && args[0]=="--restore-backup"){
                if(MessageBox.Show("Восстановить статистику из выбранной копии? Текущая база будет сохранена отдельно.",L("Desktop95"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)
                {
                    if(!ProtectionFlow.RestoreBackup(args[1]))return 0;
                    MessageBox.Show("Статистика восстановлена. Откройте РТН снова.",L("Desktop95"));
                }
                return 0;
            }
            while(true)
            {
                int result=Session(args,smoke);
                if(result<ProtectionFlow.ChangeBase || result>ProtectionFlow.ChangeBase+2)return result;
                ProtectionFlow.Change((Protection)(result-ProtectionFlow.ChangeBase));
                args=["--window"];
            }
        }
        catch (Exception e)
        {
            if (smoke)
                File.AppendAllText("smoke.log", e.ToString());
            else
                MessageBox.Show(e.Message, L("Desktop95"));
            return 1;
        }
    }

    static int Session(string[] args,bool smoke)
    {
        var o = Load<Options>("settings.json");
        using var engine = new Engine(o);
        var notifications = new NotificationService();
        if(!smoke && o.Configured){
            var initial=new Dashboard(engine,o);
            initial.RefreshLive();
            notifications.RestoreHistory(initial,o,Load<Journal>("journal.json"));
        }
        bool tray = o.Configured && !smoke && args.Contains("--tray");
        var action = tray
            ? ColdTray.Run(o, engine, notifications) : TrayAction.Open;
        if (action == TrayAction.Exit){notifications.Office.Flush();return 0;}
        if(smoke)return RunWindow(o,engine,notifications,true,false,false);
        notifications.Office.Flush();
        if(tray)o.Save();
        return CollectorHost.Run(o,engine,action,notifications.Progress);
    }

    // Keep WPF off the startup path until the user actually requests a window.
    internal static int RunWindow(Options o, ICollector engine, NotificationService notifications, bool smoke, bool hidden, bool startup,bool probe=false)
    {
        var app = new Application();
        var win = new Shell(o, engine, smoke, hidden, notifications);
        app.DispatcherUnhandledException += (_, e) =>
        {
            Vault.Log(e.Exception);
            if (smoke)
                File.AppendAllText("smoke.log", e.Exception.ToString());
            else
                MessageBox.Show(e.Exception.Message);
            e.Handled = true;
            app.Shutdown(1);
        };
        win.Loaded += async (_, _) =>
        {
            if(probe)await win.ExerciseWindow();
            else if (smoke)
                await win.Smoke();
            else if (startup)
            {
                startup = false;
                await ReleaseUpdates.Check(o, win.Quit);
            }

        };
        if(probe){win.ShowInTaskbar=false;win.ShowActivated=false;win.WindowStartupLocation=WindowStartupLocation.Manual;win.Left=-26000;}
        if (hidden)
        {
            app.MainWindow = win;
            new System.Windows.Interop.WindowInteropHelper(win).EnsureHandle();
            win.ToggleWidget();
            if(probe)win.Dispatcher.InvokeAsync(()=>win.ExerciseWidget());
            return app.Run();
        }
        return app.Run(win);
    }
}



