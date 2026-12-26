namespace RTN;
static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Contains("--check"))
            return Check.Run();
        if (args.Contains("--test"))
            return Tests.Run();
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
            var app = new Application();
            var o = Load<Options>("settings.json");
            using var engine = new Engine(o);
            bool hidden = o.Configured && !smoke && args.Contains("--tray");
            var win = new Shell(o, engine, smoke, hidden);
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
                
            };
            if (hidden)
            {
                app.MainWindow = win;
                new System.Windows.Interop.WindowInteropHelper(win).EnsureHandle();
                return app.Run();
            }
            return app.Run(win);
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
}



