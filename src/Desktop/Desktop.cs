using System.Windows.Interop;

namespace RTN;
partial class Shell
{
    [DllImport("user32.dll")]
    static extern bool RegisterHotKey(IntPtr h, int id, uint modifiers, uint key);
    [DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr h, out System.Drawing.Rectangle rect);
    [DllImport("user32.dll")]
    static extern int GetWindowLongW(IntPtr h, int n);
    [DllImport("user32.dll")]
    static extern int SetWindowLongW(IntPtr h, int n, int value);
    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, int flags);
    static bool Full() => DesktopStatus.Full();

    readonly Forms.NotifyIcon tray = new();
    bool quitting, hot, smokeMode;
    Window? widget;
    Action? renderWidget;
    void SetupTray(bool smoke)
    {
        smokeMode = smoke;
        var menu = new Forms.ContextMenuStrip();
        void Item(string s, Action act) => menu.Items.Add(s, null, (_, _) => Dispatcher.Invoke(() => Safe(act)));
        Item(L("Desktop91"), Restore);
        Item(L("Desktop92"), Toggle);
        Item(L("Desktop93"), ToggleWidget);
        Item(L("Desktop94"), Quit);
        tray.Icon = new System.Drawing.Icon(Path.Combine(AppContext.BaseDirectory, "tray.ico"));
        tray.ContextMenuStrip = menu;
        tray.Text = L("Desktop95");
        tray.Visible = !smoke;
        tray.DoubleClick += (_, _) => Restore();
    }

    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
    static readonly string[] Keys = ["Ctrl + Alt + T","Ctrl + Alt + R","Ctrl + Alt + M"];
    void Register(IntPtr h)
    {
        if(hot) UnregisterHotKey(h,42);
        hot=RegisterHotKey(h,42,0x4003,Keys[o.Shortcut][^1]);
    }
    void Hotkey()
    {
        var h = new WindowInteropHelper(this).Handle;
        Register(h);
        HwndSource.FromHwnd(h)?.AddHook((IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled) =>
        {
            if (msg == 0x312 && w == 42)
            {
                ToggleWidget();
                handled = true;
            }

            return IntPtr.Zero;
        });
    }

    void Restore()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    void Toggle()
    {
        if (!o.Configured)
        {
            Restore();
            return;
        }

        engine.Pause(!engine.Net.Paused);
        if (IsVisible)
            Go(page);
    }

    void ReturnIfIdle()
    {
        if(engine is not WindowCollector || quitting || !o.Configured)return;
        Dispatcher.InvokeAsync(()=>
        {
            if(quitting || IsVisible || widget!=null || panels.Count!=0 || engine is WindowCollector {Installing:true} || ReleaseUpdates.InProgress)return;
            ShutdownDesktop(CollectorHost.ReturnToTray);
        });
    }

    internal void Quit()=>ShutdownDesktop(0);

    void ShutdownDesktop(int code)
    {
        if(quitting)return;
        RewardBanner.Clear();
        notifications.Office.Flush();
        if(engine is WindowCollector remote)remote.Handoff(notifications.Progress,new(page,vm.Period,vm.From,vm.To,settingsTab,calendarUnit,calendarDate));
        quitting = true;
        timer.Stop();
        ReleasePage();
        tray.ContextMenuStrip?.Dispose();
        tray.Icon?.Dispose();
        tray.Dispose();
        foreach(var window in panels.Keys.ToArray())window.Close();
        widget?.Close();
        o.Save();
        Application.Current.Shutdown(code);
    }

    void BackgroundTick()
    {
        foreach(var update in panels.Values.ToArray())update();
        tray.Text = DesktopStatus.Text(vm);
        if(!IsVisible)ReturnIfIdle();
        if (widget != null)
        {
            if (o.HideGame && Full())
                widget.Hide();
            else
            {
                if (!widget.IsVisible)
                    widget.Show();
                renderWidget?.Invoke();
            }
        }

        if (o.Configured && engine.Net.Active && !engine.Net.Paused)
        {
            int before=state.Won.Count;
            notifications.Evaluate(vm,o,state,Notice,o.Sounds && Full());
            if (before!=state.Won.Count && page==7 && IsVisible) Go(7);
        }
    }

    Border WidgetPreview()
    {
        var label=Live(()=>L("Desktop112",Pct(Stats.Share(vm.S.Totals.Today.Abroad.Total,vm.S.Totals.Today.Web.Total)),vm.Cost),16,B(o.Tint),true);
        var speed=Live(()=>o.Widget==0?vm.SpeedText(vm.Rate.Total):vm.Both(vm.Rate),15,Brushes.White,true);
        var details=Live(()=>o.Widget==0?"":L("WidgetDemo")+"  ·  "+vm.Size(vm.S.Totals.Today.Web.Total),13,Brushes.LightGray);
        var box=Card(label,speed,details);
        box.Background=B("#141D24");
        box.BorderThickness=new(3,1,1,1);
        string previous="";
        void Preview()
        {
            if(previous!=o.Tint) {label.Foreground=box.BorderBrush=B(o.Tint);previous=o.Tint;}
            box.Opacity=o.Opacity;
            details.Visibility=o.Widget==0?Visibility.Collapsed:Visibility.Visible;
        }
        Preview();updates.Add(Preview);
        var preview=Card(Text(L("WidgetPreview"),18,Ink,true),Divider(),box,Text(L("Desktop99"),13,Muted));
        preview.VerticalAlignment=VerticalAlignment.Top;
        return preview;
    }

    Border WidgetOptions() => Card(Text(L("Desktop97") + (hot ? Keys[o.Shortcut] : L("Desktop98")), 18), Text(L("Desktop99"), 12, Muted), Line(Pick(Keys,o.Shortcut,i=>{
        o.Shortcut=i; o.Save(); Register(new WindowInteropHelper(this).Handle); Go(10);
    }),Pick([L("Desktop100"), L("Desktop101"), L("Desktop102")], o.Widget, i =>
    {
        o.Widget = i;
        o.Save();
    }), Pick(Forms.Screen.AllScreens.Select(x => x.DeviceName).ToArray(), Math.Min(o.Monitor, Forms.Screen.AllScreens.Length - 1), i =>
    {
        o.Monitor = i;
        o.Save();
    })), Line(Flag(L("Desktop103"), o.Top, v => o.Top = v), Flag(L("Desktop104"), o.Fixed, v => o.Fixed = v), Flag(L("Desktop105"), o.Pass, v => o.Pass = v), Flag(L("Desktop106"), o.HideGame, v => o.HideGame = v)), Line(Field(L("Desktop107"), o.Opacity * 100, s => o.Opacity = (double)Number(s, 10, 100) / 100), Field(L("Desktop108"), o.Zoom * 100, s => o.Zoom = (double)Number(s, 50, 250) / 100), Field(L("Desktop109"), o.Tint, s =>
    {
        B(s);
        o.Tint = s;
    })), Btn(L("Desktop110"), ToggleWidget));
    internal void ToggleWidget()
    {
        if (widget != null)
        {
            widget.Close();
            widget = null;
            renderWidget = null;
            ReturnIfIdle();
            return;
        }

        if (Application.Current.Resources.MergedDictionaries.Count==0) Theme();
        var screens = Forms.Screen.AllScreens;
        var screen = screens[Math.Min(o.Monitor, screens.Length - 1)];
        var area = screen.WorkingArea;
        var p = o.Positions.GetValueOrDefault(screen.DeviceName, [area.Right - 345d, area.Top + 30d]);
        var main = Text("", 15, B(o.Tint), true);
        var detail = Text("", 13, Brushes.White);
        var transfer = Text("",18,Brushes.White,true);
        var liveDot=new System.Windows.Shapes.Ellipse{Width=7,Height=7,Margin=new(5,0,5,0),Fill=B(o.Tint)};
        var panel = Stack(Row(liveDot,main),transfer,detail);
        detail.Foreground=B("#B9C9C8");
        detail.LineHeight=21;
        if(o.Widget==0) detail.Visibility=Visibility.Collapsed;
        var actions = new List<Action>();
        int before = updates.Count;
        if (o.Widget == 2)
        {
            var ring = Ring(() => vm.S.Totals.Today.Rows(vm.S.Time)[..3], 108);
            ((TextBlock)ring.Children[1]).Foreground=Brushes.White;
            var graph = Plot([L("Desktop111")], [[]], 95);
            panel.Children.Add(Split(ring, graph));
            actions.Add(() => graph.Set([vm.S.Line.Recent(vm.S.Time-59)
                .Select(s => (s.Values[0].Total+s.Values[1].Total+s.Values[2].Total)/125000d).ToArray()]));
            actions.AddRange(updates.Skip(before));
            updates.RemoveRange(before, updates.Count - before);
        }

        var box = Card(panel);
        box.Background = B("#141D24");
        box.BorderBrush=B(o.Tint);box.Padding=M(12);box.BorderThickness=new Thickness(3,1,1,1);
        box.LayoutTransform = new ScaleTransform(o.Zoom, o.Zoom);
        var w = widget = new Window
        {
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            ShowInTaskbar = false,
            Topmost = o.Top,
            Opacity = smokeMode && engine is WindowCollector?0:o.Opacity,
            ShowActivated=false,
            ResizeMode = ResizeMode.NoResize,
            SizeToContent = SizeToContent.WidthAndHeight,
            Content = box
        };
        box.Width = o.Widget==0?272:336;
        renderWidget = () =>
        {
            var day=vm.S.Totals.Today;
            liveDot.Fill=engine.Net.Active&&!engine.Net.Paused?main.Foreground:Brushes.Gray;
            main.Text = L("Desktop112", Pct(Stats.Share(day.Abroad.Total, day.Web.Total)), vm.Cost);
            transfer.Text=o.Widget==0?vm.SpeedText(vm.Rate.Total):vm.Both(vm.Rate);
            transfer.FontSize=o.Widget==0?20:14;
            detail.Text = "RU " + vm.Size(day.Ru.Total) + "   /   " + vm.Size(day.Abroad.Total)
                + (o.AllPaid ? "\n"+L("FromFirstByte") : L("Desktop113", vm.Remaining))
                + (o.Widget == 2 ? L("Desktop114") + Pct(day.Index)
                    + (o.AllPaid ? "" : "  ·  " + vm.Eta(vm.Remaining, vm.Average)) : "");
            foreach (var a in actions)
                a();
        };
        w.Closed+=(_,_)=>{widget=null;renderWidget=null;ReturnIfIdle();};
        renderWidget();
        w.Show();
        var h = new WindowInteropHelper(w).Handle;
        if (o.Pass)
            SetWindowLongW(h, -20, GetWindowLongW(h, -20) | 0x20 | 0x80000);
        void Place(int x, int y, Forms.Screen sc)
        {
            GetWindowRect(h, out var rect);
            var b = sc.WorkingArea;
            int right = Math.Max(b.Left, b.Right - (rect.Width - rect.X)), bottom = Math.Max(b.Top, b.Bottom - (rect.Height - rect.Y));
            x = x < b.Left + 18 ? b.Left : x > right - 18 ? right : x;
            y = y < b.Top + 18 ? b.Top : y > bottom - 18 ? bottom : y;
            SetWindowPos(h, 0, x, y, 0, 0, 21);
            o.Positions[sc.DeviceName] = [x, y];
        }

        Place((int)p[0], (int)p[1], screen);
        w.MouseLeftButtonDown += (_, _) =>
        {
            if (o.Fixed)
                return;
            w.DragMove();
            GetWindowRect(h, out var r);
            Place(r.X, r.Y, Forms.Screen.FromHandle(h));
            o.Save();
        };
    }
}

