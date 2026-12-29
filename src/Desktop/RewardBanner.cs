using D = System.Drawing;
namespace RTN;

// Shared by the cold tray and the WPF message loop. The popup never takes focus.
sealed class RewardBanner : Forms.Form
{
    static readonly Queue<(string title, int level, Options options, bool preview)> pending = new();
    static RewardBanner? current;
    static readonly string[] colors = ["#D2E0EC", "#64DEA5", "#6DB7FF", "#C799FF", "#FFBC62", "#FF737C"];
    readonly Forms.Timer timer = new() { Interval = 32 };
    readonly Stopwatch age = new();
    readonly int target;
    readonly Options settings;
    readonly bool preview;
    protected override bool ShowWithoutActivation => true;
    protected override Forms.CreateParams CreateParams
    {
        get { var p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x80; return p; }
    }
    RewardBanner(string title, int level, Options o, bool test)
    {
        settings = o; preview = test;
        AutoScaleMode = Forms.AutoScaleMode.None;
        FormBorderStyle = Forms.FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = Forms.FormStartPosition.Manual;
        ClientSize = new D.Size(376, 96);
        BackColor = D.Color.FromArgb(25, 34, 41);
        var accent = D.ColorTranslator.FromHtml(colors[level]);
        Controls.Add(new Forms.Panel { Dock = Forms.DockStyle.Left, Width = 5, BackColor = accent });
        void AddText(string text, int y, float size, D.Color color, int height)
        {
            var label = new Forms.Label
            {
                Text = text,
                Left = 19,
                Top = y,
                Width = 346,
                Height = height,
                Font = new D.Font("Segoe UI", size, D.FontStyle.Bold),
                ForeColor = color,
                AutoEllipsis = true,
                UseMnemonic = false
            };
            label.Click += (_, _) => Close();
            Controls.Add(label);
        }
        AddText((test ? "ПРОСЛУШИВАНИЕ" : "НАГРАДА") + "   /   " + L("Rewards" + (257 + level)).ToUpper(), 10, 9, accent, 20);
        AddText(title, 34, 12, D.Color.White, 58);
        var screens = Forms.Screen.AllScreens;
        var area = screens[Math.Clamp(o.BannerMonitor, 0, screens.Length - 1)].WorkingArea;
        Left = o.Corner % 2 == 0 ? area.Left + 16 : area.Right - Width - 16;
        target = o.Corner < 2 ? area.Top + 16 : area.Bottom - Height - 16;
        Top = target;
        Opacity = 0;
        timer.Tick += (_, _) =>
        {
            double ms = age.Elapsed.TotalMilliseconds;
            if (ms >= 4000 || !preview && (settings.Quiet || DesktopStatus.Full())) { Close(); return; }
            double fraction = Math.Clamp(Math.Min(ms / 210, (4000 - ms) / 320), 0, 1);
            Opacity = fraction;
            Top = target + (int)((1 - fraction) * (settings.Corner < 2 ? -18 : 18));
        };
        Shown += (_, _) =>
        {
            age.Start(); timer.Start();
            if (o.AwardSound || test) Chime.Play(level, o.VolumePercent);
        };
        FormClosed += (_, _) => { timer.Dispose(); current = null; Next(); };
    }
    public static void Enqueue(string title, int level, Options o, bool test = false)
    {
        if (!test && (o.Quiet || DesktopStatus.Full())) return;
        if (pending.Count < 66) pending.Enqueue((title, level, o, test));
        Next();
    }
    static void Next()
    {
        while (current == null && pending.TryDequeue(out var x))
        {
            if (!x.preview && (x.options.Quiet || DesktopStatus.Full())) continue;
            current = new RewardBanner(x.title, x.level, x.options, x.preview);
            current.Show();
        }
    }
    public static void Clear() { pending.Clear(); current?.Close(); }
}
