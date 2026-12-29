namespace RTN;

static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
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
            if(args.Length==2 && args[0]=="--restore-backup"){
                if(MessageBox.Show("Восстановить статистику из выбранной копии? Текущая база будет сохранена отдельно.",L("Desktop95"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)
                {
                    Store.Restore(args[1]);
                    MessageBox.Show("Статистика восстановлена. Откройте РТН снова.",L("Desktop95"));
                }
                return 0;
            }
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
            return RunWindow(o, engine, notifications, smoke, action == TrayAction.Widget, !ColdTray.CheckedAtStartup);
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

    // Keep WPF off the startup path until the user actually requests a window.
    static int RunWindow(Options o, Engine engine, NotificationService notifications, bool smoke, bool hidden, bool startup)
    {
        var app = new Application();
        var win = new Shell(o, engine, smoke, hidden, notifications);
        app.DispatcherUnhandledException += (_, e) =>
        {
            File.WriteAllText(FileAt("error.log"), e.Exception.ToString());
            if (smoke)
                File.AppendAllText("smoke.log", e.Exception.ToString());
            else
                MessageBox.Show(e.Exception.Message);
            e.Handled = true;
            app.Shutdown(1);
        };
        win.Loaded += async (_, _) =>
        {
            if (smoke)
                await win.Smoke();
            else if (startup)
            {
                startup = false;
                await ReleaseUpdates.Check(o, win.Quit);
            }

        };
        if (hidden)
        {
            app.MainWindow = win;
            new System.Windows.Interop.WindowInteropHelper(win).EnsureHandle();
            win.ToggleWidget();
            return app.Run();
        }
        return app.Run(win);
    }
}



