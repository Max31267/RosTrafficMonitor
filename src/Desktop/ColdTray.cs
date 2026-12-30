namespace RTN;

enum TrayAction { Exit, Open, Widget }

static class DesktopStatus
{
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out System.Drawing.Rectangle rect);

    public static bool Full()
    {
        var h = GetForegroundWindow();
        var area = Forms.Screen.FromHandle(h).Bounds;
        // GetWindowRect returns the right and bottom coordinates in the last two fields.
        return GetWindowRect(h, out var r) && r.X <= area.Left && r.Y <= area.Top
            && r.Width >= area.Right && r.Height >= area.Bottom;
    }

    public static string Text(Dashboard vm) => L("Desktop96") + vm.Size(vm.S.Totals.Today.Web.Total)
        + "\n" + vm.Both(vm.Rate) + "\n" + vm.Percent.ToString("N1") + " %";
}

// This loop runs only while the desktop process is absent.
sealed class ColdTray : Forms.NativeWindow, IDisposable
{
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);

    readonly Forms.ApplicationContext loop = new();
    readonly Forms.NotifyIcon icon = new();
    readonly Forms.ContextMenuStrip menu = new();
    readonly Forms.Timer timer = new() { Interval = 1000 };
    readonly bool registered;
    readonly CancellationTokenSource lifetime=new();
    Task checking=Task.CompletedTask;
    bool finishing;
    TrayAction action;
    public static bool CheckedAtStartup { get; private set; }

    ColdTray(Options o, Engine engine, NotificationService notifications,bool startup,bool probe)
    {
        var vm = new Dashboard(engine, o);
        var journal = Load<Journal>("journal.json");
        long lastNotice = 0;
        void Notice(string text) => journal.Notice(text, o, icon, ref lastNotice,notifications.AwardLevel,notifications.Office.DeliverBanner);
        void Tick()
        {
            vm.RefreshLive();
            icon.Text = DesktopStatus.Text(vm);
            if ((engine.Net.Active || probe) && !engine.Net.Paused)
                notifications.Evaluate(vm, o, journal, Notice, o.Sounds && DesktopStatus.Full());
        }
        icon.Icon = new System.Drawing.Icon(Path.Combine(AppContext.BaseDirectory, "tray.ico"));
        icon.ContextMenuStrip = menu;
        menu.Items.Add(L("Desktop91"), null, (_, _) => Finish(TrayAction.Open));
        menu.Items.Add(L("Desktop92"), null, (_, _) => engine.Pause(!engine.Net.Paused));
        menu.Items.Add(L("Desktop93"), null, (_, _) => Finish(TrayAction.Widget));
        menu.Items.Add(L("Desktop94"), null, (_, _) => Finish(TrayAction.Exit));
        icon.DoubleClick += (_, _) => Finish(TrayAction.Open);
        icon.Text = L("Desktop95");
        icon.Visible = !probe;
        CreateHandle(new Forms.CreateParams { Parent = new IntPtr(-3) });
        registered = !probe && RegisterHotKey(Handle, 42, 0x4003, "TRM"[Math.Clamp(o.Shortcut, 0, 2)]);
        timer.Tick += (_, _) =>
        {
            try { Tick(); }
            catch (Exception ex) { engine.Error = "Трей · " + ex.GetType().Name; icon.Text = engine.Error; }
        };
        void Startup(object? sender, EventArgs args)
        {
            timer.Tick -= Startup;
            CheckedAtStartup = true;
            checking = ReleaseUpdates.Check(o, () => Finish(TrayAction.Exit), tray: true,lifetime:lifetime.Token);
        }
        if(startup)timer.Tick += Startup;
        timer.Start();
    }

    async void Finish(TrayAction next)
    {
        if(finishing)return;
        finishing=true;
        lifetime.Cancel();
        if(next!=TrayAction.Exit)await checking;
        action = next;
        loop.ExitThread();
    }

    protected override void WndProc(ref Forms.Message m)
    {
        if (m.Msg == 0x312 && m.WParam == 42) Finish(TrayAction.Widget);
        else base.WndProc(ref m);
    }

    public static TrayAction Run(Options o, Engine engine, NotificationService notifications,bool startup=true, Func<bool>? done=null)
    {
        using var tray = new ColdTray(o, engine, notifications,startup,done!=null);
        if(done!=null)tray.timer.Tick+=(_,_)=>{if(done())tray.Finish(TrayAction.Exit);};
        Forms.Application.Run(tray.loop);
        return tray.action;
    }

    public void Dispose()
    {
        RewardBanner.Clear();
        lifetime.Cancel();lifetime.Dispose();
        timer.Dispose();
        if (registered) UnregisterHotKey(Handle, 42);
        DestroyHandle();
        icon.Visible = false;
        icon.Icon?.Dispose();
        icon.Dispose();
        menu.Dispose();
        loop.Dispose();
    }
}
