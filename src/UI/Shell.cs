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
    readonly ICollector engine;
    readonly DispatcherTimer timer = new()
    {
        Interval = TimeSpan.FromSeconds(1)
    };
    static void Fade(UIElement e) => e.BeginAnimation(OpacityProperty, new DoubleAnimation(.74, 1, TimeSpan.FromMilliseconds(160)){FillBehavior=FillBehavior.Stop});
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
    PageBody body = new();
    string[] NeutralPages = [L("Shell270"), L("Shell271"), L("Shell272"), L("Shell273"), L("Shell274"), L("Rewards264"), L("Charts54"), L("Shell275"), L("Shell276"), L("Shell277"), L("Shell278"), L("Sites"),"Календарь"];
    string[] Pages => o.Humor && o.Jokes.Titles ? [L("Shell270"), L("Shell279"), L("Shell280"), L("Shell273"), L("Shell281"), L("Shell282"), L("Rewards202"), L("Shell283"), L("Shell276"), L("Shell277"), L("Shell284"), L("Sites"),"Календарь"] : NeutralPages;

    string Debt => o.Humor ? L("Shell285") : L("Shell286");

    public Shell(Options options, ICollector source, bool smoke = false, bool hidden = false, NotificationService? previous = null)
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
        if(engine is WindowCollector {LastView:{Page:>=0} last})
        {
            page=last.Page;vm.Period=last.Period;vm.From=last.From;vm.To=last.To;
            settingsTab=last.Tab;calendarUnit=last.CalendarUnit;calendarDate=last.CalendarDate;
            if(page==12)SetCalendar(calendarDate,calendarUnit);
        }
        vm.history.Ready=()=>Dispatcher.InvokeAsync(()=>{
            if(!IsVisible || quitting || !vm.Loading || !o.Configured)return;
            Safe(()=>{
                vm.Update(page,page==0 && !o.Hidden.Contains(1) && interval==4);
                if(vm.Loading)return;
                if(waitingForReport){Go(8);return;}
                foreach(var refresh in updates.ToArray())refresh();
            });
        });
        vm.RefreshLive();
        Title = L("Desktop95");
        FontFamily = new("Segoe UI Variable Text, Segoe UI");
        Width = Math.Min(1530, SystemParameters.WorkArea.Width * .94);
        Height = Math.Min(1040, SystemParameters.WorkArea.Height * .94);
        MinWidth = 620;
        MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        using var ico = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        if (ico != null) Icon=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
        PreviewMouseDown+=(_,e)=>{
            if(e.ChangedButton==MouseButton.XButton1 && o.Configured)e.Handled=Back();
        };
        PreviewKeyDown+=(_,e)=>{
            if(e.Key==System.Windows.Input.Key.System && e.SystemKey==System.Windows.Input.Key.Left &&
               Keyboard.Modifiers==ModifierKeys.Alt && o.Configured)e.Handled=Back();
        };
        SetupTray(smoke);
        if(!hidden) Theme();
        if (!o.Configured) Wizard(0);
        else if (!hidden) Go(page);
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
            if(!smoke)Hotkey();
            Backdrop();
        };
        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible && o.Configured && !quitting)
            {
                ReleasePage();
                Content=null;
                vm.ClearCache();
                ReturnIfIdle();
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
            Background = CanvasBrush;
        }
    }

    void Theme()
    {
        if(o.WindowsTheme)o.Light=WindowsLight();
        var app = Application.Current;
        var theme = new ThemesDictionary
        {
            Theme = o.Light ? ApplicationTheme.Light : ApplicationTheme.Dark
        };
        if (app.Resources.MergedDictionaries.Count == 0)
        {
            app.Resources.MergedDictionaries.Add(theme);
            app.Resources.MergedDictionaries.Add(new ControlsDictionary());
            app.Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("/RosTrafficMonitor;component/src/UI/Styles.xaml",UriKind.Relative)});
        }
        else
            app.Resources.MergedDictionaries[0] = theme;
        Background = CanvasBrush;
        app.Resources["RtnAccent"]=Accent;
        app.Resources["RtnRule"]=Rule;
        app.Resources["RtnOnAccent"]=OnAccent;
        app.Resources["RtnTrack"]=B(o.Light?"#768896":"#526272");
        app.Resources["SystemAccentColorPrimaryBrush"]=Accent;
        Foreground = Ink;
        Backdrop();
    }

    TextBlock? statusLine;
    void Pulse()
    {
        if(engine is WindowCollector remote)remote.Poll();
        bool visible=IsVisible && o.Configured;
        if(visible && o.WindowsTheme && Environment.TickCount64>=nextThemeCheck)
        {
            nextThemeCheck=Environment.TickCount64+5000;
            if(WindowsLight()!=o.Light){Theme();Go(page);return;}
        }
        if (visible) vm.Update(page,page==0 && !o.Hidden.Contains(1) && interval==4);
        else vm.RefreshLive();
        if(visible && engine.Sites.Visible)RefreshSites();
        BackgroundTick();
        if (visible && vm.Loading && statusLine!=null)
            statusLine.Text = vm.Status+"    /    "+(o.Level==3 ? Lexicon.Pick(Lexicon.Lines("loading"),page.ToString()):L("WaitingForData"));
        if (visible && !vm.Loading)
        {
            if (waitingForReport) { Go(8); return; }
            foreach (var a in updates.ToArray()) a();
        }
    }

    bool waitingForReport;
    void Go(int index,bool remember=true)
    {
        if(index!=page && remember && Content!=null)
        {
            RememberPage();
            entity=null;
        }
        bool ready=index==8 && waitingForReport && page==8 && !vm.Loading;
        if(ready)CurrentPage.Release();
        else ReleasePage();
        page=index;
        vm.Detail=entity!=null || index==6 && indexUnit==0;
        engine.Sites.Visible=index is 11 or 12 || index==0 && !o.Hidden.Contains(3);
        vm.Update(index,index==0 && !o.Hidden.Contains(1) && interval==4);
        if(engine.Sites.Visible)RefreshSites();
        waitingForReport=index==8 && vm.Loading;
        var root=new DockPanel{Background=CanvasBrush};
        var left=Navigation(index,root);
        body=new();
        Add(PageHeader(index));
        if(entity!=null && index==entity.Value.kind)EntityPage();
        else if(index==12)HistoryPage();
        else switch (page)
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

        MountPage(index,root,left);
    }
    void Add(params UIElement[] items)
    {
        foreach (var item in items)
            body.Children.Add(item);
    }

    void OpenUrl(string url)
    {
        if(o.Offline && url.StartsWith("https:",StringComparison.OrdinalIgnoreCase))
        {MessageBox.Show("В автономном режиме внешние ссылки отключены.");return;}
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }
}


