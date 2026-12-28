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

    Brush Surface => B(o.Light ? "#F6F8F8" : "#2C3235");
    Brush Rule => B(o.Light ? "#D5DDDE" : "#363D40");
    Brush Rail => B(o.Light ? "#E9EEEF" : "#101315");
    Brush Tone(int i) => B(o.Light ? new[]{"#007651","#A54C08","#58667A","#006D98"}[i] : colors[i]);

    Brush Ink => B(o.Light ? "#182325" : "#F3F5F6");

    Brush Muted => B(o.Light ? "#506064" : "#AFBABC");

    Brush PanelBrush => B(o.Light ? "#FFFFFF" : "#202427");

    Brush Accent => B(o.Light ? "#007665" : "#64DEC0");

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
        Padding = M(16),
        CornerRadius = new(8),
        Margin = M(6),
        Background = PanelBrush,
        BorderBrush = B(o.Light ? "#DAE1E2" : "#32383B"),
        BorderThickness = M(1)
    };
    Button Btn(string name, Action action, bool primary = false)
    {
        var b = new Button
        {
            Content = name,
            Margin = M(4),
            Padding = new(14, 8, 14, 8),
            Background = primary ? Accent : Surface,
            Foreground = primary ? B(o.Light ? "#FFFFFF" : "#081626") : Ink,
            BorderBrush = primary ? Accent : Rule,
            BorderThickness = M(1),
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

    public Shell(Options options, Engine source, bool smoke = false, bool hidden = false, NotificationService? previous = null)
    {
        if (previous != null) notifications = previous;
        Language=System.Windows.Markup.XmlLanguage.GetLanguage(CultureInfo.CurrentUICulture.Name);
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
        o = options;
        engine = source;
        vm = new(engine, o);
        vm.RefreshLive();
        Title = L("Desktop95");
        FontFamily = new("Segoe UI Variable Text, Segoe UI");
        Width = Math.Min(1370, SystemParameters.WorkArea.Width * .94);
        Height = Math.Min(910, SystemParameters.WorkArea.Height * .94);
        MinWidth = 880;
        MinHeight = 590;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        using var ico = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        if (ico != null) Icon=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
        SetupTray(smoke);
        if(!hidden) Theme();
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
                statusLine=null;
                Content = null;
                body = new StackPanel();
                icons.Clear();
                vm.Release();
                engine.Sites.Visible=false;
            }
            else if (IsVisible && Content == null && o.Configured)
            {
                if (Application.Current.Resources.MergedDictionaries.Count==0) Theme();
                Go(page);
            }
        };
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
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
            Background = B(o.Light ? "#F3F5F5" : "#16191B");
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
        Background = B(o.Light ? "#F3F5F5" : "#16191B");
        Foreground = Ink;
        Backdrop();
    }

    TextBlock? statusLine;
    void Pulse()
    {
        bool visible=IsVisible && o.Configured;
        if (visible) vm.Update(page,page==0 && interval==4);
        else vm.RefreshLive();
        BackgroundTick();
        if (visible && vm.Loading && statusLine!=null)
            statusLine.Text = vm.Status+"    /    "+L("WaitingForData");
        if (visible && !vm.Loading)
        {
            if (waitingForReport) { Go(8); return; }
            foreach (var a in updates.ToArray()) a();
        }
    }

    TextBlock Glyph(int code,Brush color)
    {
        var t=Text(char.ConvertFromUtf32(code),16,color);
        t.FontFamily=new("Segoe Fluent Icons, Segoe MDL2 Assets");
        t.Width=21;
        return t;
    }

    static DockPanel Row(UIElement start,UIElement rest)
    {
        var dock=new DockPanel();
        DockPanel.SetDock(start,Dock.Left);
        dock.Children.Add(start);dock.Children.Add(rest);
        return dock;
    }

    static DockPanel Ends(UIElement start,UIElement end)
    {
        var dock=new DockPanel();
        DockPanel.SetDock(end,Dock.Right);
        dock.Children.Add(end);dock.Children.Add(start);
        return dock;
    }

    Border Divider()=>new(){Height=1,Background=Rule,Margin=new(4,10,4,10)};

    Grid WithEmptyState(DataGrid grid)
    {
        var host=new Grid();
        host.Children.Add(grid);
        var note=Text(L("Charts28"),16,Muted);
        note.HorizontalAlignment=HorizontalAlignment.Center;
        note.IsHitTestVisible=false;
        void Sync()=>note.Visibility=grid.Items.Count==0?Visibility.Visible:Visibility.Collapsed;
        Sync();updates.Add(Sync);
        grid.ItemContainerGenerator.ItemsChanged+=(_,_)=>Sync();
        host.Children.Add(note);
        return host;
    }

    void StyleTable(DataGrid grid)
    {
        grid.Margin=M(6);
        grid.RowHeight=double.NaN;grid.MinRowHeight=46;grid.HorizontalScrollBarVisibility=ScrollBarVisibility.Auto;grid.ColumnWidth=new DataGridLength(1,DataGridLengthUnitType.Star);
        grid.RowBackground=PanelBrush;
        grid.AlternatingRowBackground=B(o.Light?"#F6F9F9":"#24292C");
        grid.GridLinesVisibility=DataGridGridLinesVisibility.Horizontal;
        grid.HorizontalGridLinesBrush=Rule;
        grid.ColumnHeaderHeight=42;
        grid.FontSize=14;
        grid.BorderThickness=M(1);
        grid.BorderBrush=Rule;
        grid.CanUserResizeRows=false;
    }

    bool waitingForReport;
    void Go(int index)
    {
        page = index;
        updates.Clear();
        engine.Sites.Visible=index==11;
        if (index!=8 || !waitingForReport) vm.Release();
        vm.Update(index,index==0 && interval==4);
        waitingForReport=index==8 && vm.Loading;
        var nav = Stack();
        var logo = Line(new Image {Source=Brand(),Width=40,Height=40,Margin=M(4)},
            Stack(Text(L("Preferences156"),20,Ink,true),Text(L("Desktop95"),12,Muted)));
        logo.Margin=new(6,0,0,12);
        nav.Children.Add(logo);
        int[] icons = [0xe80f,0xe71d,0xe774,0xe909,0xe81c,0xe9d2,0xe9d9,0xe734,0xe9f9,0xea8f,0xe713,0xe71b];
        foreach(int id in new[]{0,1,2,11,3,4,5,6,7,8,9,10})
        {
            if(id is 0 or 4 or 9)
            {
                var heading=Text(L(id==0?"Shell287":id==4?"Analysis":"Tools"),11,Muted,true);
                heading.Margin=new(16,16,0,6);
                nav.Children.Add(heading);
            }
            bool selected=id==index;
            var button=Btn("",()=>Go(id));
            button.ToolTip=Pages[id];
            button.Margin=new(0,1,0,1);button.HorizontalAlignment=HorizontalAlignment.Stretch;
            button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            button.Padding=new(10,4,0,4);
            button.Background=selected?B(o.Light?"#CBE9E0":"#203B35"):Brushes.Transparent;
            button.BorderThickness=M(0);
            var icon=Glyph(icons[id],selected?Accent:Muted);
            button.Content=Row(icon,Text(NeutralPages[id],14,selected?Accent:Ink,selected));
            System.Windows.Automation.AutomationProperties.SetName(button,NeutralPages[id]);
            nav.Children.Add(button);
        }
        var footer=Stack(Divider(),Btn("IP Geolocation by DB-IP",()=>OpenUrl("https://db-ip.com/")));
        var side=new DockPanel();
        DockPanel.SetDock(footer,Dock.Bottom);side.Children.Add(footer);
        side.Children.Add(new ScrollViewer{Content=nav,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        var left=new Border{Child=side,Background=Rail,Width=213,Padding=new(10,16,8,12),BorderBrush=Rule,BorderThickness=new(0,0,1,0)};
        var tools=Line();
        var header=Stack(Ends(Text(Pages[index],28,Ink,true),tools));
        header.Margin=new(3,0,3,12);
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

            if(vm.Period==8) header.Children.Add(filter); else tools.Children.Add(filter);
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
                if (waitingForReport) Add(Text(L("WaitingForData"))); else Report();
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
        var status=statusLine=Live(()=>vm.Status,13,Muted);
        var lamp=new System.Windows.Shapes.Ellipse{Width=8,Height=8,Margin=M(8)};
        void Signal()=>lamp.Fill=engine.Net.Paused?Muted:engine.Net.Active?Accent:Tone(1);
        Signal();updates.Add(Signal);
        var actions=Line(Btn(engine.Net.Paused?L("Shell288"):L("Shell289"),Toggle),Btn(L("Desktop93"),ToggleWidget));
        var ribbon=new Border{Background=Rail,Padding=new(18,3,18,3),Child=Ends(Row(lamp,status),actions),BorderBrush=Rule,BorderThickness=new(0,1,0,0)};
        DockPanel.SetDock(ribbon,Dock.Bottom);root.Children.Add(ribbon);
        root.Children.Add(new ScrollViewer { Content = body, Padding = new(22,18,22,28), VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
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


