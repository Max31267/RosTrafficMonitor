using System.Windows.Interop;
namespace RTN;
partial class Shell{
 [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr h,int id,uint modifiers,uint key);
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out System.Drawing.Rectangle rect);
 [DllImport("user32.dll")]static extern int GetWindowLongW(IntPtr h,int n);
 [DllImport("user32.dll")]static extern int SetWindowLongW(IntPtr h,int n,int value);
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int cx,int cy,int flags);
 static bool Full(){
 var h=GetForegroundWindow();var area=Forms.Screen.FromHandle(h).Bounds;
 return GetWindowRect(h,out var r)&&r.X<=area.Left&&r.Y<=area.Top&&r.Width>=area.Right&&r.Height>=area.Bottom;
 }
 readonly Forms.NotifyIcon tray=new();
 bool quitting,hot;
 Window? widget;
 Action? renderWidget;
 void SetupTray(bool smoke){
 var menu=new Forms.ContextMenuStrip();
 void Item(string s,Action act)=>menu.Items.Add(s,null,(_,_)=>Dispatcher.Invoke(()=>Safe(act)));
 Item("Открыть",Restore);Item("Пауза / Продолжить",Toggle);Item("Виджет",ToggleWidget);Item("Выход",Quit);
 tray.Icon=new System.Drawing.Icon(Path.Combine(AppContext.BaseDirectory,"tray.ico"));
 tray.ContextMenuStrip=menu;tray.Text="РосТрафикНадзор";tray.Visible=!smoke;tray.DoubleClick+=(_,_)=>Restore();
 }
 void Hotkey(){
 var h=new WindowInteropHelper(this).Handle;
 hot=RegisterHotKey(h,42,0x4003,0x54);
 HwndSource.FromHwnd(h)?.AddHook((IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled)=>{if(msg==0x312&&w==42){ToggleWidget();handled=true;}return IntPtr.Zero;});
 }
 void Restore(){Show();WindowState=WindowState.Normal;Activate();}
 void Toggle(){if(!o.Configured){Restore();return;}engine.Pause(!engine.Net.Paused);Go(page);}
 void Quit(){quitting=true;timer.Stop();tray.Dispose();widget?.Close();o.Save();Application.Current.Shutdown();}
 void BackgroundTick(){
 tray.Text=("РТН  ·  "+vm.Size(vm.Total.Total)+"\n"+vm.Both(vm.Rate)+"\n"+vm.Percent.ToString("N1")+" %");
 if(widget!=null){
 if(o.HideGame&&Full())widget.Hide();
 else {if(!widget.IsVisible)widget.Show();renderWidget?.Invoke();}}
 if(o.Configured)Evaluate();
 }
 Border WidgetOptions()=>Card(Text("Виджет  ·  "+(hot?"Ctrl + Alt + T":"Горячая клавиша занята"),18),Text("Повторно откройте виджет для применения изменений.",12,Muted),
 Line(Pick(["Минимальный","Стандартный","Расширенный"],o.Widget,i=>{o.Widget=i;o.Save();}),Pick(Forms.Screen.AllScreens.Select(x=>x.DeviceName).ToArray(),Math.Min(o.Monitor,Forms.Screen.AllScreens.Length-1),i=>{o.Monitor=i;o.Save();})),
 Line(Flag("Поверх окон",o.Top,v=>o.Top=v),Flag("Закрепить",o.Fixed,v=>o.Fixed=v),Flag("Пропускать клики",o.Pass,v=>o.Pass=v),Flag("Скрывать в играх",o.HideGame,v=>o.HideGame=v)),
 Line(Field("Прозрачность, %",o.Opacity*100,s=>o.Opacity=(double)Number(s,10,100)/100),Field("Масштаб, %",o.Zoom*100,s=>o.Zoom=(double)Number(s,50,250)/100),Field("Цвет #RRGGBB",o.Tint,s=>{B(s);o.Tint=s;})),Btn("Показать / скрыть",ToggleWidget));
 void ToggleWidget(){
 if(widget!=null){widget.Close();widget=null;renderWidget=null;return;}
 var screens=Forms.Screen.AllScreens;var screen=screens[Math.Min(o.Monitor,screens.Length-1)];var area=screen.WorkingArea;
 var p=o.Positions.GetValueOrDefault(screen.DeviceName,[area.Right-345d,area.Top+30d]);
 var main=Text("",15,B(o.Tint),true);var detail=Text("",13,Brushes.White);var panel=Stack(main,detail);
 var actions=new List<Action>();int before=updates.Count;
 if(o.Widget==2){
 var ring=Ring(()=>vm.Web,108);((TextBlock)ring.Children[1]).Foreground=Brushes.White;
 var graph=Plot(["Мбит/с"],[[]],95);panel.Children.Add(Split(ring,graph));
 actions.Add(()=>((LiveChartsCore.SkiaSharpView.LineSeries<double>)graph.Series.First()).Values=vm.S.Seconds.TakeLast(60).Select(s=>s.Values.Take(3).Sum(v=>v.Total)/125000d).ToArray());
 actions.AddRange(updates.Skip(before));updates.RemoveRange(before,updates.Count-before);}
 var box=Card(panel);box.Background=B("#111C2E");box.LayoutTransform=new ScaleTransform(o.Zoom,o.Zoom);
 var w=widget=new Window{WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,ShowInTaskbar=false,Topmost=o.Top,Opacity=o.Opacity,ResizeMode=ResizeMode.NoResize,SizeToContent=SizeToContent.WidthAndHeight,Content=box};
 box.Width=320;
 renderWidget=()=>{
 main.Text=$"РТН    {Pct(Stats.Share(vm.Amount[1].Total,vm.Total.Total))}    ·    ≈ {vm.Cost:N2} ₽";
 detail.Text=o.Widget==0?vm.SpeedText(vm.Rate.Total):vm.Both(vm.Rate)+"\nRU "+vm.Size(vm.Amount[0].Total)+"   /   "+vm.Size(vm.Amount[1].Total)+$"\nОсталось {vm.Remaining:N2} ГБ"+(o.Widget==2?"\nИндекс "+Pct(vm.Web.Index())+"  ·  "+vm.Eta(vm.Remaining,vm.Average):"");
 foreach(var a in actions)a();};
 renderWidget();w.Show();var h=new WindowInteropHelper(w).Handle;
 if(o.Pass)SetWindowLongW(h,-20,GetWindowLongW(h,-20)|0x20|0x80000);
 void Place(int x,int y,Forms.Screen sc){
 GetWindowRect(h,out var rect);var b=sc.WorkingArea;
 int right=Math.Max(b.Left,b.Right-(rect.Width-rect.X)),bottom=Math.Max(b.Top,b.Bottom-(rect.Height-rect.Y));
 x=x<b.Left+18?b.Left:x>right-18?right:x;y=y<b.Top+18?b.Top:y>bottom-18?bottom:y;
 SetWindowPos(h,0,x,y,0,0,21);o.Positions[sc.DeviceName]=[x,y];}
 Place((int)p[0],(int)p[1],screen);
 w.MouseLeftButtonDown+=(_,_)=>{if(o.Fixed)return;w.DragMove();GetWindowRect(h,out var r);Place(r.X,r.Y,Forms.Screen.FromHandle(h));o.Save();};
 }
}
