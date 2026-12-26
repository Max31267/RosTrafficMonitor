global using System.Windows;
global using System.Windows.Controls;
global using System.Windows.Media;
global using System.Windows.Media.Animation;
global using System.Windows.Input;
global using static RTN.Dashboard;
global using Forms = System.Windows.Forms;
using System.Windows.Threading;
using Wpf.Ui.Appearance;
using Wpf.Ui.Markup;

namespace RTN;
partial class Shell : Window
{
    readonly Dashboard vm;
    readonly Options o;
    readonly Engine engine;
    readonly DispatcherTimer timer = new()
    {
        Interval = TimeSpan.FromSeconds(1)
    };
    readonly List<Action> updates = [];
    readonly string[] colors = ["#34D399", "#FB923C", "#94A3B8", "#38BDF8"];
    static ImageSource Brand()
    {
        var group = new DrawingGroup();
        using (var dc = group.Open())
        {
            var pen = new Pen(B("#52E3BD"),12);
            var dark = B("#101D32");
            dc.DrawRoundedRectangle(dark,null,new Rect(0,0,256,256),60,60);
            dc.DrawEllipse(null,pen,new Point(128,128),89,89);
            dc.DrawEllipse(null,new Pen(pen.Brush,7),new Point(128,128),42,89);
            var wave = Geometry.Parse("M22 135 H83 L110 94 139 163 165 123 H231");
            dc.DrawGeometry(null,new Pen(dark,28),wave);
            dc.DrawGeometry(null,new Pen(Brushes.White,12),wave);
            dc.DrawEllipse(Brushes.White,null,new Point(231,123),10,10);
        }
        group.Freeze();
        return new DrawingImage(group);
    }

    static Brush B(string hex)
    {
        var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        b.Freeze();
        return b;
    }

    Brush Ink => B(o.Light ? "#132039" : "#EDF4FF");

    Brush Muted => B(o.Light ? "#506078" : "#A2B4CA");

    Brush PanelBrush => B(o.Light ? "#FFFFFF" : "#172236");

    Brush Accent => B(o.Light ? "#007665" : "#56E4BF");

    static Thickness M(double n) => new(n);
    static StackPanel Stack(params UIElement[] elements)
    {
        var s = new StackPanel();
        foreach (var e in elements)
            s.Children.Add(e);
        return s;
    }

    static WrapPanel Line(params UIElement[] elements)
    {
        var s = new WrapPanel();
        foreach (var e in elements)
            s.Children.Add(e);
        return s;
    }

    static Grid Split(UIElement a, UIElement b, double ratio = 1)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new() { Width = new(ratio, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        Grid.SetColumn(b, 1);
        g.Children.Add(a);
        g.Children.Add(b);
        return g;
    }

    TextBlock Text(string text, double size = 14, Brush? color = null, bool bold = false) => new()
    {
        Text = text,
        FontSize = size,
        TextWrapping = TextWrapping.Wrap,
        Foreground = color ?? Ink,
        Margin = new(5, 4, 5, 4),
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
        VerticalAlignment = VerticalAlignment.Center
    };
    TextBlock Live(Func<string> get, double size = 14, Brush? color = null, bool bold = false)
    {
        var t = Text(get(), size, color, bold);
        updates.Add(() =>
        {
            var v = get();
            if (v != t.Text)
                t.Text = v;
        });
        return t;
    }

    Border Card(params UIElement[] items) => new()
    {
        Child = Stack(items),
        Padding = M(14),
        CornerRadius = new(15),
        Margin = M(5),
        Background = PanelBrush,
        BorderBrush = B(o.Light ? "#E2E8F0" : "#24344A"),
        BorderThickness = M(1)
    };
    Button Btn(string name, Action action, bool primary = false)
    {
        var b = new Button
        {
            Content = name,
            Margin = M(4),
            Padding = new(14, 8, 14, 8),
            Background = primary ? Accent : PanelBrush,
            Foreground = primary ? B(o.Light ? "#FFFFFF" : "#081626") : Ink,
            BorderThickness = M(0),
            Cursor = Cursors.Hand
        };
        b.Click += (_, _) => Safe(action);
        return b;
    }

    ComboBox Pick(string[] names, int i, Action<int> change)
    {
        var c = new ComboBox
        {
            ItemsSource = names,
            SelectedIndex = i,
            Margin = M(4),
            MinWidth = 106,
            VerticalAlignment = VerticalAlignment.Center
        };
        c.SelectionChanged += (_, _) => Safe(() => change(c.SelectedIndex));
        return c;
    }

    ProgressBar Bar(Func<double> value, string color)
    {
        var b = new ProgressBar
        {
            Minimum = 0,
            Maximum = 100,
            Height = 6,
            Foreground = B(color),
            Margin = M(5)
        };
        void Set()
        {
            b.Value = Math.Clamp(value(), 0, 100);
        }

        Set();
        updates.Add(Set);
        return b;
    }

    static void Fade(UIElement e) => e.BeginAnimation(OpacityProperty, new DoubleAnimation(.1, 1, TimeSpan.FromMilliseconds(270)));
    void Safe(Action a)
    {
        try
        {
            a();
        }
        catch (Exception e)
        {
            MessageBox.Show(this, e.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    int page;
    StackPanel body = new();
    string[] NeutralPages = [L("Shell270"), L("Shell271"), L("Shell272"), L("Shell273"), L("Shell274"), L("Rewards264"), L("Charts54"), L("Shell275"), L("Shell276"), L("Shell277"), L("Shell278"), L("Sites")];
    string[] Pages => o.Humor ? [L("Shell270"), L("Shell279"), L("Shell280"), L("Shell273"), L("Shell281"), L("Shell282"), L("Rewards202"), L("Shell283"), L("Shell276"), L("Shell277"), L("Shell284"), L("Sites")] : NeutralPages;

    string Debt => o.Humor ? L("Shell285") : L("Shell286");

    public Shell(Options options, Engine source, bool smoke = false, bool hidden = false)
    {
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
        o = options;
        engine = source;
        vm = new(engine, o);
        vm.Update();
        Title = L("Desktop95");
        FontFamily = new("Segoe UI Variable Text, Segoe UI");
        Width = Math.Min(1370, SystemParameters.WorkArea.Width * .94);
        Height = Math.Min(910, SystemParameters.WorkArea.Height * .94);
        MinWidth = 880;
        MinHeight = 590;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Icon = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!)!.Handle, Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
        SetupTray(smoke);
        Theme();
        if (!o.Configured) Wizard(0);
        else if (!hidden) Go(0);
        timer.Tick += (_, _) => Safe(Pulse);
        timer.Start();
        StateChanged += (_, _) =>
        {
            if (WindowState == WindowState.Minimized)
                Hide();
        };
        Closing += (_, e) =>
        {
            if (!quitting)
            {
                e.Cancel = true;
                Hide();
            }
        };
        SourceInitialized += (_, _) =>
        {
            Hotkey();
            Backdrop();
        };
        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible && o.Configured)
            {
                updates.Clear();
                Content = null;
                body = new StackPanel();
                icons.Clear();
                _ = ReleaseDashboard();
            }
            else if (IsVisible && Content == null && o.Configured)
                Go(page);
        };
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
    async Task ReleaseDashboard()
    {
        await Task.Delay(1500);
        if (!IsVisible && !quitting)
        {
            // Release detached charts and their native backing buffers once per hide.
            GC.Collect(2, GCCollectionMode.Aggressive, true, true);
        }
    }

    void Backdrop()
    {
        var handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero)
            return;
        int mode = o.Light ? 0 : 1, backdrop = 2;
        DwmSetWindowAttribute(handle, 20, ref mode, 4);
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621) && DwmSetWindowAttribute(handle, 38, ref backdrop, 4) == 0)
        {
            System.Windows.Interop.HwndSource.FromHwnd(handle)!.CompositionTarget.BackgroundColor = Colors.Transparent;
            Background = B(o.Light ? "#F2F5F9" : "#0D1626");
        }
    }

    void Theme()
    {
        var app = Application.Current;
        var theme = new ThemesDictionary
        {
            Theme = o.Light ? ApplicationTheme.Light : ApplicationTheme.Dark
        };
        if (app.Resources.MergedDictionaries.Count == 0)
        {
            app.Resources.MergedDictionaries.Add(theme);
            app.Resources.MergedDictionaries.Add(new ControlsDictionary());
        }
        else
            app.Resources.MergedDictionaries[0] = theme;
        Background = B(o.Light ? "#F2F5F9" : "#0D1626");
        Foreground = Ink;
        Backdrop();
    }

    void Pulse()
    {
        vm.Update();
        BackgroundTick();
        if (IsVisible)
            foreach (var a in updates.ToArray())
                a();
    }

    void Go(int index)
    {
        page = index;
        updates.Clear();
        vm.Update();
        var nav = Stack(Line(new Image { Source = Brand(), Width = 36, Height = 36, Margin = M(5) }, Stack(Text(L("Preferences156"), 21, Accent, true), Text(L("Desktop95"), 11, Muted))), Text(L("Shell287"), 11, Muted, true));
        int[] icons = [0xe80f, 0xe71d, 0xe774, 0xe909, 0xe81c, 0xe9d2, 0xe9d9, 0xe734, 0xe9f9, 0xea8f, 0xe713, 0xe71b];
        foreach (int i in new[]{0,1,2,11,3,4,5,6,7,8,9,10})
        {
            int id = i;
            var button = Btn("", () => Go(id));
            button.ToolTip = NeutralPages[i];
            button.HorizontalContentAlignment = HorizontalAlignment.Left;
            button.Padding = M(4);
            button.Background = i == index ? B(o.Light ? "#D6F4EA" : "#203E43") : Brushes.Transparent;
            var glyph = Text(char.ConvertFromUtf32(icons[i]), 16, i == index ? Accent : Muted);
            glyph.FontFamily = new("Segoe Fluent Icons, Segoe MDL2 Assets");
            var label = Text(Pages[i], 13, i == index ? Accent : Ink, i == index);
            label.Width = 144;
            button.Content = Line(glyph, label);
            nav.Children.Add(button);
        }

        nav.Children.Add(Btn(engine.Net.Paused ? L("Shell288") : L("Shell289"), Toggle));
        nav.Children.Add(Btn(L("Desktop93"), ToggleWidget));
        nav.Children.Add(Btn("IP Geolocation by DB-IP", () => OpenUrl("https://db-ip.com/")));
        var left = new Border
        {
            Child = new ScrollViewer
            {
                Content = nav,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            },
            Background = PanelBrush,
            Width = 231,
            Padding = new(9, 18, 4, 8)
        };
        var header = Stack(Text(Pages[index], 28, Ink, true), new TextBlock { Foreground = Accent, Margin = M(5), TextWrapping = TextWrapping.Wrap });
        ((TextBlock)header.Children[1]).SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Status") { Source = vm });
        if (index <= 6 || index == 8)
        {
            var filter = Line(Pick([L("Charts35"), L("Shell290"), L("Charts36"), L("Shell291"), L("Shell292"), L("Shell293"), L("Shell294"), L("Charts38"), L("Shell295"), L("Shell296")], vm.Period, i =>
            {
                vm.Period = i;
                Go(page);
            }));
            if (vm.Period == 8)
            {
                var a = new DatePicker
                {
                    SelectedDate = vm.From,
                    Margin = M(4)
                };
                var b = new DatePicker
                {
                    SelectedDate = vm.To,
                    Margin = M(4)
                };
                filter.Children.Add(a);
                filter.Children.Add(b);
                filter.Children.Add(Btn(L("Shell297"), () =>
                {
                    if (a.SelectedDate <= b.SelectedDate)
                    {
                        vm.From = a.SelectedDate!.Value;
                        vm.To = b.SelectedDate!.Value;
                        Go(page);
                    }
                }));
            }

            header.Children.Add(filter);
        }

        body = Stack(header);
        switch (page)
        {
            case 0:
                Overview();
                break;
            case 1:
            case 2:
            case 4:
                Table();
                break;
            case 3:
                Map();
                break;
            case 5:
                Limits();
                break;
            case 6:
                IndexPage();
                break;
            case 7:
                Awards();
                break;
            case 8:
                Report();
                break;
            case 9:
                Messages();
                break;
            case 11: SitesPage(); break;
            case 10:
                Settings();
                break;
        }

        var root = new DockPanel();
        DockPanel.SetDock(left, Dock.Left);
        root.Children.Add(left);
        root.Children.Add(new ScrollViewer { Content = body, Padding = new(20, 14, 20, 24), VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = root;
        Fade(body);
    }

    void Add(params UIElement[] items)
    {
        foreach (var item in items)
            body.Children.Add(item);
    }

    static void OpenUrl(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
}


