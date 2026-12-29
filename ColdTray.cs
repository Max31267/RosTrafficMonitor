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

// No secondary process or second packet reader. On opening a window, pass
// the running engine and notification state directly to the WPF message loop.
sealed class ColdTray : Forms.NativeWindow, IDisposable
{
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);

    readonly Forms.ApplicationContext loop = new();
    readonly Forms.NotifyIcon icon = new();
    readonly Forms.ContextMenuStrip menu = new();
    readonly Forms.Timer timer = new() { Interval = 1000 };
    readonly bool registered;
    TrayAction action;
    public static bool CheckedAtStartup { get; private set; }

    ColdTray(Options o, Engine engine, NotificationService notifications)
    {
        var vm = new Dashboard(engine, o);
        var journal = Load<Journal>("journal.json");
        long lastNotice = 0;
        void Notice(string text) => journal.Notice(text, o, icon, ref lastNotice,notifications.AwardLevel,notifications.Office.DeliverBanner);
        void Tick()
        {
            vm.RefreshLive();
            icon.Text = DesktopStatus.Text(vm);
            if (engine.Net.Active && !engine.Net.Paused)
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
        icon.Visible = true;
        CreateHandle(new Forms.CreateParams { Parent = new IntPtr(-3) });
        registered = RegisterHotKey(Handle, 42, 0x4003, "TRM"[Math.Clamp(o.Shortcut, 0, 2)]);
        timer.Tick += (_, _) =>
        {
            try { Tick(); }
            catch (Exception ex) { engine.Error = "Трей · " + ex.GetType().Name; icon.Text = engine.Error; }
        };
        void Startup(object? sender, EventArgs args)
        {
            timer.Tick -= Startup;
            CheckedAtStartup = true;
            _ = ReleaseUpdates.Check(o, () =>
            {
                if (Application.Current?.MainWindow is Shell window) window.Quit();
                else Finish(TrayAction.Exit);
            }, tray: true);
        }
        timer.Tick += Startup;
        timer.Start();
    }

    void Finish(TrayAction next)
    {
        action = next;
        loop.ExitThread();
    }

    protected override void WndProc(ref Forms.Message m)
    {
        if (m.Msg == 0x312 && m.WParam == 42) Finish(TrayAction.Widget);
        else base.WndProc(ref m);
    }

    public static TrayAction Run(Options o, Engine engine, NotificationService notifications)
    {
        using var tray = new ColdTray(o, engine, notifications);
        Forms.Application.Run(tray.loop);
        return tray.action;
    }

    public void Dispose()
    {
        RewardBanner.Clear();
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
