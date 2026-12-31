using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace RTN;

partial class Shell
{
    // Use real WPF controls in a separate temporary profile. No adapter,
    // shell hotkey, autostart setting or user journal is opened for writing.
    internal static int LayoutTest(string[] args)
    {
        Home=Path.Combine(Path.GetTempPath(),"rtn-layout-"+Guid.NewGuid());
        Directory.CreateDirectory(Home);
        CultureInfo.CurrentUICulture=CultureInfo.GetCultureInfo("ru-RU");
        using var log=new StreamWriter("layout.log"){AutoFlush=true};
        try
        {
            var app=new Application();
            app.DispatcherUnhandledException+=(_,err)=>{log.WriteLine(err.Exception);err.Handled=true;app.Shutdown(1);};
            var opt=new Options{Satire=3,Quiet=true,Top=false,Ids=["test-no-adapter"]};
            bool empty=args.Contains("--empty");
            if(!empty)
            {
                string[] codes="RU US NL GB DE FR BE SE IT ES JP CA FI BY CH PT NO IN KZ CY BR KR CN TR CZ AU UA RS DK IL HK MX EG AT EE AZ PL AR HU GR RO LV IE LU LT BG SK GE AM NZ".Split();
                string[] apps=["python.exe","Discord.exe","Studio.exe","Comet.exe","Steam.exe","Codex.exe","ChatGPT.exe","RosTrafficMonitor.exe"];
                var data=new Dictionary<Key,Volume>();
                var t=Now-90;
                for(int i=0;i<720;i++){
                    string code=codes[i%codes.Length];
                    string name=i%67==0?new string('W',88)+".exe":i%3==0?"client-"+(i%130)+".exe":apps[i%apps.Length];
                    data[new(t-i*40,code,name)]=new((long)(48000000d/(1+i%codes.Length)*3),70000+i*101);
                }
                data[new(t,"??","")]=new(46000000,2200000);
                data[new(t,"LAN","System.exe")]=new(1500000000,400000000);
                using var db=new Store();
                var coverage=Enumerable.Range(1,480).ToDictionary(i=>Now-Now%60-i*60,i=>60L);
                db.Write(data,coverage,null,new(){[new(t,1,"Studio.exe")]=5300000,[new(t,2,"RU")]=7800000});
                var journal=new Journal();
                foreach(int i in new[]{0,1,6,25,26,28,31,32})journal.Won[i]=DateTime.Now.AddHours(-i);
                string[] titles=["Rewards177","Rewards179","Rewards186","Rewards222","Rewards224","Rewards228","Rewards234","Rewards236"];
                journal.History.AddRange(journal.Won.OrderByDescending(x=>x.Value).Select((k,i)=>k.Value.ToString("g")+"   ·   "+L("Rewards256")+L(titles[i])+"»"));
                journal.Save();
            }
            if(args.Contains("--encrypted"))
            {
                opt.Save();
                var pass=Guid.NewGuid().ToString("N");
                VaultMigration.Change(Protection.Password,pass);
                Vault.Set(Protection.Plain,null);
                Vault.Set(Protection.Password,Vault.Unlock(File.ReadAllBytes(Vault.PathName),pass));
                ProtectionFlow.Verify(Vault.Key);
                opt=Load<Options>("settings.json");
                log.WriteLine("Password profile reopened");
            }
            using var e=new Engine(opt);
            opt.Configured=true;
            var w=new Shell(opt,e,true){ShowInTaskbar=false,ShowActivated=false,
                WindowStartupLocation=WindowStartupLocation.Manual,Left=-26000,Top=-22000};
            w.timer.Stop();
            if(!empty){
                w.notifications.RestoreHistory(w.vm,opt,w.state);
                w.state.Won[27]=DateTime.Today;
                opt.DataCache=true;
            }
            if(!empty)
            {
                for(int i=0;i<120;i++){
                    long down=(long)(2400000*(1.15+Math.Sin(i*.28)*.56+Math.Cos(i*.7)*.29)+(i%11)*22000);
                    e.Current.Line.Record(new(Now-119+i,[new(down/3,i*436),new(down,down/9),new(down/25,20),default],default),Now-Now%3600,[9000000,10000000,200000,0,18000000]);
                }
                for(int i=0;i<80;i++){
                    var flow=new Flow(IPAddress.Loopback,i+1400,IPAddress.Parse("8.8.8.8"),443,6);
                    e.Net.Queue.Writer.TryWrite(new(flow,true,62000/(i+1),Now,new(i switch{0=>"googlevideo.com",1=>"steamcontent.com",2=>"twitch.tv",3=>"discord.com",4=>"yandex.ru",_=>"service"+i+".net"})));
                }
            }
            w.Loaded+=async (_,_)=>{
                try{
                    await w.VerifyLayout(args,log);
                    log.WriteLine("PASS");
                    w.Quit();
                }catch(Exception ex){log.WriteLine(ex);app.Shutdown(1);}
            };
            return app.Run(w);
        }
        catch(Exception ex){log.WriteLine(ex);return 1;}
    }

    async Task VerifyLayout(string[] args,StreamWriter log)
    {
        void Check(bool ok,string detail){if(!ok)throw new InvalidOperationException(detail);}
        async Task Ready()
        {
            await Dispatcher.Yield(DispatcherPriority.Background);
            // A tick can roll the read boundary forward and start a fresh query.
            // Check after the tick, never race a second Pulse against the assertion.
            var elapsed=Stopwatch.StartNew();
            do
            {
                Pulse();
                if(!vm.Loading)break;
                await Task.Delay(20);
            }while(elapsed.Elapsed<TimeSpan.FromSeconds(15));
            UpdateLayout();
            Check(!vm.Loading,"Archive timeout: "+vm.Status);
        }
        if(args.Contains("--navigation-test"))
        {
            vm.Period=5;
            var saved=(vm.Period,vm.From,vm.To);
            OpenCalendar(DateTime.Today.AddDays(-1),1);await Ready();
            Go(0);await Ready();
            bool restored=saved==(vm.Period,vm.From,vm.To);
            Go(3);await Ready();
            var search=Descendants<TextBox>(body).First(b=>b.ToolTip as string=="Страна или код");
            search.Text="Франция";
            search.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(this)!,Environment.TickCount,System.Windows.Input.Key.Enter){RoutedEvent=Keyboard.KeyDownEvent});
            var country=Descendants<Button>(body).Single(x=>x.Content as string==L("OpenCountry"));
            country.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Ready();
            Check(page==2,"France link");
            bool button=Descendants<Button>(body).Any(x=>x.Content is string title && title.Contains("Назад"));
            RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.XButton1){RoutedEvent=Mouse.PreviewMouseDownEvent});
            await Ready();
            log.WriteLine($"calendar restores period={restored}, back button={button}, mouse returns to map={page==3}");
            Check(restored && button && page==3 && selectedMapCountry=="FR","calendar and back navigation");
            Go(5);await Ready();
            Check(!Descendants<TextBlock>(body).Any(t=>t.Text.Contains("Симуляция тарифа")) &&
                Descendants<TextBlock>(body).Any(t=>t.Text==L("AccountTitle")),"account instead of simulator");
            return;
        }
        void Capture(string name)
        {
            var el=(FrameworkElement)Content;
            // Render at the requested logical size, independent of OS window bounds.
            el.Measure(new Size(el.Width,el.Height));
            el.Arrange(new Rect(0,0,el.Width,el.Height));
            foreach(var x in Descendants<FrameworkElement>(el).Where(x=>x is PageBody or Viewbox))
                x.BeginAnimation(OpacityProperty,null);
            double f=Math.Min(1,1600d/el.ActualWidth);
            int px=(int)Math.Round(el.ActualWidth*f),py=(int)Math.Round(el.ActualHeight*f);
            var shot=new RenderTargetBitmap(px,py,96*f,96*f,PixelFormats.Pbgra32);
            shot.Render(el);
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(shot));
            using var stream=File.Create(name+".png");
            png.Save(stream);
        }
        (int w,int h)[] sizes=[(1440,940),(640,900),(2560,1440),(1080,1920),(3840,2160),(1366,768),
            (1920,1080),(1920,1200),(3440,1440),(5120,1440),(960,1080),(1440,2560),(2160,3840),(1280,720)];
        bool mapOnly = args.Contains("--map-only");
        int checks=0;
        var matrix=sizes.Take(args.Contains("--matrix")?sizes.Length:2).ToList();
        if(args.Contains("--matrix"))
        {
            foreach(var screen in new[]{(1920,1080),(3840,2160),(1440,2560),(3440,1440)})
                foreach(var scale in new[]{1.25,1.50,1.75,2.0})
                    matrix.Add(((int)(screen.Item1/scale),(int)(screen.Item2/scale)));
        }
        foreach(bool light in new[]{false,true})
        {
            o.Light=light;o.Humor=!light;Theme();
            foreach(var size in matrix.Distinct())
            {
                Width=size.w+32;Height=size.h+65;
                await Dispatcher.Yield(DispatcherPriority.Background);
                for(int i=0;i<13;i++)
                {
                    if (mapOnly && i != 3) continue;
                    if(i==12)OpenCalendar(DateTime.Today,2);else Go(i);
                    await Ready();
                    if(i==12){await Task.Delay(150);Pulse();}
                    if(i==11 && !args.Contains("--empty"))
                    {
                        for(int retry=0;retry<60 && engine.Sites.Items.Length==0;retry++)await Task.Delay(50);
                        Pulse();UpdateLayout();
                    }
                    var root=(FrameworkElement)Content;
                    root.Width=size.w;
                    root.Height=size.h;
                    root.HorizontalAlignment=HorizontalAlignment.Left;
                    root.VerticalAlignment=VerticalAlignment.Top;
                    UpdateLayout();
                    await Dispatcher.Yield(DispatcherPriority.Background);
                    UpdateLayout();
                    Check(Math.Abs(root.ActualWidth-size.w)<=1 && Math.Abs(root.ActualHeight-size.h)<=1 && body.ActualWidth>0,"empty or clamped root "+i);
                    Check(body.ActualWidth<root.ActualWidth,"width overflow "+i);
                    log.WriteLine($"{size.w}x{size.h} light={light} page={i} actual={root.ActualWidth}x{root.ActualHeight} body={body.ActualWidth}x{body.ActualHeight}");
                    if(i is 1 or 2 or 4 or 11)
                    {
                        var grid=Descendants<DataGrid>(body).Single();
                        if (i == 11)
                        {
                            var headers = Descendants<System.Windows.Controls.Primitives.DataGridColumnHeader>(grid)
                                .Where(h => h.Column != null && h.IsVisible).ToArray();
                            Check(headers.Length >= 2 && headers.All(h => h.Template == headers[0].Template), "sites header theme");
                        }
                        Check(grid.ActualHeight>155,"small grid "+i);
                        if(size.h>800)Check(grid.ActualHeight>size.h*.42,"unused height "+i);
                        if(!args.Contains("--empty"))Check(grid.Items.Count>0,"missing rows "+i);
                        if(args.Contains("--empty"))Check(grid.Items.Count==0,"unexpected rows "+i);
                        if(grid.Items.Count>0 && i!=11 && !light && size==(1440,940)){
                            grid.SelectedIndex=0;
                            UpdateLayout();
                            var (cols,rows)=VisibleRows(grid);
                            Check(rows.Length==grid.Items.Count && cols.Contains("Name") && !cols.Contains("Icon"),"export");
                            if(i==2)Capture("details");
                            grid.UnselectAll(); UpdateLayout(); await Dispatcher.Yield(DispatcherPriority.Background);UpdateLayout();
                        }
                    }
                    await Dispatcher.Yield(DispatcherPriority.Background);UpdateLayout();
                    if(size==(1440,940) || size.w==640 || (!light && size==(2560,1440)) || i==0 && size.w==3840)
                        Capture($"{size.w}-{(light?"light":"dark")}-{i}");
                    if (mapOnly)
                    {
                        var view = Descendants<Viewbox>(body).Single(v => v.Child is Canvas { Width: 1080 });
                        var host = (Grid)view.Parent;
                        Check(Descendants<Border>(host).Any(b => b.Child is TextBlock && b.IsVisible && b.Opacity > 0), "map labels");
                        var transform = (TransformGroup)view.RenderTransform;
                        var zoom = (ScaleTransform)transform.Children[0];
                        host.RaiseEvent(new System.Windows.Input.MouseWheelEventArgs(
                            System.Windows.Input.Mouse.PrimaryDevice, Environment.TickCount, 720)
                            { RoutedEvent = UIElement.MouseWheelEvent });
                        UpdateLayout();
                        Check(Math.Abs(zoom.ScaleX - Math.Pow(1.2, 6)) < .001, "map wheel");
                        await Task.Delay(220);
                        var land = (Canvas)((Canvas)view.Child).Children[0];
                        Check(land.CacheMode == null, "map restores vector outlines after zoom");
                        Capture($"zoom-{size.w}-{light}");
                        if (args.Contains("--map-bench"))
                        {
                            var move = (Action<double, double>)host.Tag;
                            foreach (bool wheel in new[] {false,true})
                            {
                                long start = GC.GetAllocatedBytesForCurrentThread();
                                var watch = Stopwatch.StartNew();
                                for(int n=0;n<80;n++)
                                {
                                    move(n%20<10 ? 3 : -3, wheel ? (n%2==0 ? 1.05 : 1/1.05) : 1);
                                    UpdateLayout();
                                }
                                watch.Stop();
                                log.WriteLine($"wheel={wheel} ms={watch.Elapsed.TotalMilliseconds:F2} bytes={GC.GetAllocatedBytesForCurrentThread()-start}");
                                if (!wheel)
                                {
                                    var pan = (TranslateTransform)transform.Children[1];
                                    var labels = (Canvas)host.Children[1];
                                    double before = pan.X;
                                    move(before > 0 ? -170 : 170, 1);
                                    Check(Math.Abs(pan.X-before)>120 && labels.RenderTransform == pan &&
                                        land.CacheMode is BitmapCache && !land.IsHitTestVisible, $"map drag {before}->{pan.X} labels={labels.RenderTransform==pan} cache={land.CacheMode} hit={land.IsHitTestVisible}");
                                    Check(labels.Children.Cast<Border>().Any(b => b.Opacity > 0), "labels during drag");
                                    move(before-pan.X, 1);
                                    host.RaiseEvent(new System.Windows.Input.MouseEventArgs(
                                        System.Windows.Input.Mouse.PrimaryDevice, Environment.TickCount)
                                        { RoutedEvent = UIElement.LostMouseCaptureEvent });
                                    Check(land.CacheMode == null && land.IsHitTestVisible, "map drag release");
                                }
                            }
                        }
                        Descendants<Button>(body).Single(b => b.Content as string == L("Atlas6"))
                            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        UpdateLayout();
                        Check(zoom.ScaleX == 1, "map reset");
                    }
                    checks++;
                }
            }
            if (mapOnly) continue;
            for(settingsTab=0;settingsTab<8;settingsTab++)
            {
                Go(10);
                await Ready();
                if(settingsTab==6){
                    var section=(FrameworkElement)Content;
                    section.Width=light?720:1420;section.Height=1000;UpdateLayout();
                    Capture(light?"protection-light":"protection-dark");
                    Check(Descendants<TextBlock>(body).Any(t=>t.Text==L("VaultTitle")),"protection card");
                }
                if(settingsTab==5){
                    var section=(FrameworkElement)Content;
                    section.Width=1420;section.Height=1000;UpdateLayout();
                    Capture(light?"satire-light":"satire-dark");
                    Check(Descendants<TextBlock>(body).Any(t=>t.Text=="Архив секретных материалов"),"satire archive");
                }
                if(settingsTab!=0)continue;
                Check(Descendants<Button>(body).Any(b=>b.Content as string==L("UpdateCheck")),"manual update button");
                var offers=Descendants<CheckBox>(body).Single(c=>(c.Content as TextBlock)?.Text==L("AutoUpdate"));
                bool enabled=o.AutoUpdate;
                offers.IsChecked=!enabled;
                Check(Load<Options>("settings.json").AutoUpdate!=enabled,"update preference");
                offers.IsChecked=enabled;
                Check(Load<Options>("settings.json").AutoUpdate==enabled,"restore update preference");
            }
            settingsTab=0;
        }
        if (mapOnly) { log.WriteLine($"Map layouts {checks}"); return; }
        Width=1440;Height=940;
        o.Blocks.Reverse();o.Hidden.Add(1);o.Hidden.Add(3);
        Go(0);await Ready();
        Check(!engine.Sites.Visible,"hidden site leaderboard skips publication");
        o.Blocks.Reverse();o.Hidden.Clear();
        var panelScreen=Forms.Screen.AllScreens[0].DeviceName;
        OpenMini(new("A",panelScreen,3,o.Tint,1));
        OpenMini(new("B",panelScreen,12,o.Tint,1));
        Check(panels.Count==2,"two independent widgets");
        foreach(var w in panels.Keys.ToArray())w.Close();
        Check(panels.Count==0,"widget cleanup");
        if(!args.Contains("--empty"))
        {
            // Switching a shared period must not change either archive.
            engine.SiteMode(true);
            var expected=engine.Current.Totals.All.Web.Total;
            long totalSites=engine.ReadSites(0,Now+60,false).Items.Sum(x=>x.Total.Total);
            Check(totalSites>0,"session imported into archive");
            foreach(int period in new[]{7,0,2,3,4,5,6,9,8,1,7})
            {
                vm.Period=period;Go(11);await Ready();
                var wait=Stopwatch.StartNew();
                while(siteBusy && wait.ElapsedMilliseconds<8000)await Task.Delay(20);
                Check(!siteBusy && !SiteStatus.Contains("Ошибка"),"site period read "+period);
                if(period==7)Check(periodSites.Sum(x=>x.Total.Total)==totalSites,"all sites after switches");
                Go(2);await Ready();
                Check(vm.Period==period,"countries period");
                if(period==7)Check(vm.Total.Total==expected,"traffic after switches");
            }
            engine.SiteMode(false);
            Check(engine.ReadSites(0,Now+60,false).Items.Sum(x=>x.Total.Total)==totalSites,"disabled recording keeps archive");
            Check(!o.RecordSites && vm.Period==7,"recording independent of filter");
            var selectedSite=engine.ReadSites(0,Now+60,false).Items.First(x=>x.Name!="").Name;
            OpenEntity(11,selectedSite);await Ready();
            var deadline=Stopwatch.StartNew();
            while(siteBusy && deadline.ElapsedMilliseconds<8000)await Task.Delay(20);
            Check(activity.Count>0 && activity.Sum(x=>x.Bytes.Total)==periodSites.Single().Total.Total,"site details match aggregate");
            BackToList();await Ready();
            log.WriteLine("Unified periods and recording OK");
            vm.Period=5;
            o.DataCache=true;
            vm.ClearCache();
            Go(6);
            Check(vm.Total.Total>0 || !vm.Loading,"index initial summary");
            await Ready();
            var before=vm.Total;
            Go(7);await Ready();
            Go(6);
            Check(!vm.Loading && vm.history.Cache.Hits>0 && vm.Total==before,"cached index without waiting");
            log.WriteLine($"Index cache OK · {vm.history.Cache.Bytes} bytes");
            vm.ClearCache();
            o.Compact=true;
            var filter=PreferencesFor("apps");
            filter.Sort="Total";
            filter.Desc=true;
            filter.Widths["Total"]=145;
            filter.Order=["Name","Total","Down","Up"];
            filter.Hidden.Add("Cost");
            o.Save();
            o.Tables=Load<Options>("settings.json").Tables;
            Go(1);await Ready();
            var grid=Descendants<DataGrid>(body).Single();
            var total=grid.Columns.Single(c=>c.SortMemberPath=="Total");
            Check(total.DisplayIndex==1 && Math.Abs(total.Width.Value-145)<1 && grid.MinRowHeight==32,"restore column layout");
            var (names,records)=VisibleRows(grid);
            Check(names[0]=="Name" && names[1]=="Total" && !names.Contains("Cost"),"restore order + visibility");
            Check(records.Select(x=>(long)x["Total"]).SequenceEqual(records.Select(x=>(long)x["Total"]).OrderDescending()),"restore sort");
            var box=Descendants<TextBox>(body).First(b=>b.ToolTip?.ToString()==L("FindTable"));
            box.Text="Studio.exe";
            Check(VisibleRows(grid).data.Length==1,"view respects search");
            box.Text="";
            async Task Inspect(string name)
            {
                await Ready();
                var root=(FrameworkElement)Content;
                root.Width=1400;root.Height=890;
                UpdateLayout();
                Capture(name);
            }
            OpenEntity(1,"Studio.exe");await Inspect("application");
            Check(Descendants<TextBlock>(body).Any(x=>x.Text==vm.Size(vm.Web.Where(r=>r.K.App=="Studio.exe").SumV().Total)),"detail total on first refresh");
            OpenEntity(2,"RU");await Inspect("country");
            BackToList();await Ready();
            Check(entity?.key=="Studio.exe","return to application");
            BackToList();await Ready();
            Go(11);await Ready();
            OpenEntity(11,"YouTube");await Inspect("service");
            BackToList();await Ready();
            o.Humor=true;o.Light=false;Theme();
            PreferencesFor("countries").Widths["Name"]=920;
            Go(2);await Ready();
            var wide=(FrameworkElement)Content;
            wide.Width=2300;wide.Height=1260;UpdateLayout();
            var countries=Descendants<DataGrid>(body).Single();
            countries.SelectedIndex=0;
            UpdateLayout();await Dispatcher.Yield(DispatcherPriority.Background);UpdateLayout();
            Check(countries.Columns.Where(c=>c.SortMemberPath is "Status" or "Share").Count(c=>c.Visibility==Visibility.Visible)==2,"country drawer columns");
            Capture("wide-country");
            OpenCalendar(DateTime.Today,2);await Ready();await Task.Delay(200);await Inspect("calendar");
            Check(Descendants<DatePicker>(body).Count()>=2,"comparison dates");
            Check(vm.CalendarStart.DayOfWeek==DayOfWeek.Monday && vm.CalendarEnd==vm.CalendarStart.AddDays(6),"calendar week");
            OpenCalendar(DateTime.Today,1);await Ready();await Task.Delay(150);await Inspect("day");
            Check(vm.CalendarStart==vm.CalendarEnd && !Descendants<TextBlock>(body).Any(t=>t.Text=="Трафик по датам и часам"),"day without weekly heatmap");
            OpenCalendar(DateTime.Today,3);await Ready();await Task.Delay(150);await Inspect("month");
            Check(vm.CalendarStart.Day==1 && vm.CalendarEnd==vm.CalendarStart.AddMonths(1).AddDays(-1),"calendar full month");
            indexUnit=3;Go(6);await Ready();
            var indexPlot=Descendants<TrafficPlot>(body).First(x=>x.SelectPoint!=null);
            indexPlot.SelectPoint!(0);await Ready();
            Check(indexUnit==2 && indexTrail.Count==1,"month to week");
            indexTrail.Clear();indexUnit=-1;
            vm.Period=2;
            o.Contracts[DateTime.Today]=new Rate("Sample",0,10,20,1,2,false,false);
            Go(8);await Ready();
            var frozen=Cards.ToArray();
            int receipt=Cards.FindIndex(x=>x.Item1.StartsWith("Квитанция"));
            Check(receipt>=0 && Cards[receipt].Item2.EndsWith(Cards[receipt-2].Item2),"receipt agrees");
            o.Contracts.Clear();
            File.WriteAllBytes("receipt.png",Render(receipt,true,false));
            File.WriteAllBytes("summary.png",Render(0,false,false));
            Pdf("summary.pdf");
            Check(Cards.SequenceEqual(frozen) && System.Text.Encoding.ASCII.GetString(File.ReadAllBytes("summary.pdf"))
                .Contains("/Count "+frozen.Length+" /Kids"),"frozen report");
            log.WriteLine("Table settings, search, preview and PDF OK");
        }
        for(int step=0;step<4;step++){Wizard(step);UpdateLayout();}
        log.WriteLine($"Layouts {checks}");
    }
}
