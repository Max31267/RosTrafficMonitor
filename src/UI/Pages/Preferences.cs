using Microsoft.Win32;

namespace RTN;
partial class Shell
{
    CheckBox Flag(string label, bool value, Action<bool> save)
    {
        var check = new CheckBox
        {
            Style=(Style)FindResource("RtnToggle"),
            Content = Text(label,14),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            IsChecked = value,
            Margin = M(4),
            Foreground = Ink
        };
        void Changed(object sender,RoutedEventArgs args) => Safe(() =>
        {
            save(check.IsChecked == true);
            o.Save();
        });
        check.Checked+=Changed;
        check.Unchecked+=Changed;
        return check;
    }

    StackPanel Field(string title, object value, Action<string> save)
    {
        var box = new TextBox
        {
            Text = value.ToString() ?? "",
            Background=Surface,Foreground=Ink,MinWidth = 118,
            Margin = M(4)
        };
        string before = box.Text;
        box.LostKeyboardFocus += (_, _) =>
        {
            if (before == box.Text)
                return;
            try
            {
                save(box.Text.Trim());
                o.Save();
                before = box.Text;
            }
            catch
            {
                box.Text = before;
                MessageBox.Show(L("Preferences115") + title + "»");
            }
        };
        box.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter){Keyboard.ClearFocus();e.Handled=true;}};
        var field=Stack(Text(title,13,Muted),box);
        field.Width=196;field.HorizontalAlignment=HorizontalAlignment.Left;
        return field;
    }

    static decimal Number(string s, decimal min = 0, decimal max = 1_000_000_000)
    {
        var v = decimal.Parse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture);
        if (v < min || v > max)
            throw new FormatException();
        return v;
    }

    Border Driver() => Card(Text(L("Preferences116"), 18), Text(L("Preferences117")), Line(Btn(L("Preferences118"), () => OpenUrl("https://npcap.com/#download"), true), Btn(L("Preferences119"), engine.Restart)));
    Border Adapters()
    {
        var list = Stack(Text(L("Preferences120"), 18, Ink, true), Text(L("Preferences121"), 13, Muted));
        list.Children.Add(Live(()=>o.Ids.Length==0?L("AutoMode"):L("SelectAdapter",o.Ids.Length),15,Accent,true));
        var extra = Stack();
        foreach (var n in Network.Adapters().OrderByDescending(Network.Physical))
        {
            var visible = o.Ids.Contains(n.Id) || Network.Physical(n) ||
                (n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up &&
                !System.Text.RegularExpressions.Regex.IsMatch(n.Description,"WFP|QoS|Npcap Packet|WAN Miniport",System.Text.RegularExpressions.RegexOptions.IgnoreCase));
            var check = Flag(n.Name, o.Ids.Contains(n.Id), on =>
            {
                o.Ids = on ? o.Ids.Append(n.Id).Distinct().ToArray() : o.Ids.Where(id => id != n.Id).ToArray();
                engine.Restart();
            });
            check.Content = Stack(Text(n.Name,15,Ink,true),Text(n.Description,14,Muted));
            (visible ? list : extra).Children.Add(check);
        }
        if (extra.Children.Count > 0)
            list.Children.Add(new Expander { Header = L("OtherAdapters",extra.Children.Count), Content = extra, Margin=M(5) });
        return Card(list);
    }

    Border Database()
    {
        var label = Text("", 13, Accent);
        CheckBox? auto = null;
        async void Update(string? path)
        {
            label.Text = L("Preferences122");
            try
            {
                if(path==null && o.Offline){label.Text="Автономный режим. Выберите локальную базу.";return;}
                var token=path==null?o.OnlineToken:default;
                await Task.Run(() => engine.InstallGeo(path,token));
                if(engine is WindowCollector remote)remote.Poll();
                o.AutoGeo = path == null;
                if (auto != null)
                    auto.IsChecked = o.AutoGeo;
                o.Save();
                label.Text = L("Preferences123") + engine.GeoDate;
            }
            catch (Exception e)
            {
                label.Text = e.Message;
            }
        }

        return Card(Text(L("Preferences124"), 18, Ink, true), Live(() => "DB-IP Country Lite   ·   " + engine.GeoDate), Text(L("Preferences125"), 13, Muted), Line(Btn(L("Preferences126"), () => Update(null), true), Btn(L("Preferences127"), () =>
        {
            var d = new OpenFileDialog
            {
                Filter = "MaxMind DB|*.mmdb"
            };
            if (d.ShowDialog() == true)
                Update(d.FileName);
        }), Btn("IP Geolocation by DB-IP", () => OpenUrl("https://db-ip.com/"))), label, auto = Flag(L("Preferences128"), o.AutoGeo, x => o.AutoGeo = x));
    }

    Border LimitOptions() => Card(Text(L("Preferences129"),18,Ink,true),
        Field(L("Preferences131"),vm.Reference,s=>{
            decimal limit=Number(s,.001m);
            if(limit==vm.Quota)return;
            var prior=vm.Billing.ActiveRate??Rate.Legacy(o);
            if(o.Contracts.Count==0)o.Contracts[new DateTime(1970,1,1)]=prior;
            o.Contracts[DateTime.Today]=prior with{Free=limit};
            o.Limit=limit;o.AllPaid=false;
            vm.Billing.Invalidate();
            vm.RefreshLive();
        }),Text(L("LimitChange"),13,Muted),
        Line(Field(L("Preferences139"), o.Thresholds, s =>
    {
        foreach (var part in s.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            Number(part, 1, 10000);
        o.Thresholds = s;
    }), Field(L("Preferences140"), o.Bell, s => o.Bell = Number(s, .01m))));
    Border Appearance(bool wizard)
    {
        void Redraw()
        {
            Theme();
            if(wizard)Wizard(3);else Go(page);
        }
        var look=Line(Btn(L("DarkMode"),()=>{o.WindowsTheme=false;o.Light=false;o.Save();Redraw();},!o.Light),
            Btn(L("LightMode"),()=>{o.WindowsTheme=false;o.Light=true;o.Save();Redraw();},o.Light));
        return Card(Text(L("Preferences141"),18,Ink,true),Divider(),Caption(L("LookMode")),look,
            Stack(Text("Уровень сатиры",13,Muted),Pick(["Выключена","Умеренная","Полная","Цифровая диктатура"],o.Level,i=>{o.Humor=i!=0;o.Satire=i;o.Save();if(!wizard)Go(page);})),Divider(),
            Tiles(200,2,Stack(Text(L("UnitsVolume"),13,Muted),
                Pick(["МБ / ГБ","МиБ / ГиБ"],o.Binary?1:0,i=>{o.Binary=i==1;o.Save();})),
                Stack(Text(L("UnitsSpeed"),13,Muted),
                Pick([L("Desktop111"),L("Tables308")],o.Bits?0:1,i=>{o.Bits=i==0;o.Save();}))));
    }

    void Wizard(int step)
    {
        ReleasePage();
        string[] titles=[L("Network"),L("Geo"),L("Tariff"),L("Look")];
        var steps=Stack(Line(new Image{Source=Brand(),Width=44,Height=44,Margin=M(5)},Text(L("Preferences156"),23,Ink,true)),
            Text(L("Desktop95"),16,Ink,true),Divider());
        for(int i=0;i<4;i++)
        {
            var label=Text((i+1).ToString("00")+"     "+titles[i],16,i==step?Accent:Muted,i==step);
            label.Margin=new(6,14,0,14);
            steps.Children.Add(label);
        }
        var panel=Stack(Text(L("Preferences145")+(step+1)+L("Preferences146"),13,Muted),
            Text(titles[step],30,Ink,true));
        panel.MaxWidth=860;
        panel.Margin=M(20);
        panel.VerticalAlignment=VerticalAlignment.Center;
        panel.Children.Insert(0,Bar(()=>25*(step+1),colors[0]));
        if (step == 0 && !Network.Installed)
            panel.Children.Add(Driver());
        panel.Children.Add(step switch
        {
            0 => Adapters(),
            1 => Database(),
            2 => LimitOptions(),
            _ => Appearance(true)});
        if(step==0)panel.Children.Add(Flag("Автономный режим · без запросов GitHub и DB-IP",o.Offline,o.SetOffline));
        if(step==3)
            panel.Children.Add(Flag("Хранить историю сайтов локально",o.RecordSites,v=>{
                engine.SiteMode(v);
            }));
        var buttons = Line();
        if (step > 0)
            buttons.Children.Add(Btn(L("Preferences147"), () => Wizard(step - 1)));
        buttons.Children.Add(Btn(step == 3 ? L("Preferences148") : L("Preferences149"), () =>
        {
            if (step < 3)
                Wizard(step + 1);
            else
            {
                o.Configured = true;
                o.Save();
                engine.Pause(false);
                Go(0);
            }
        }, true));
        panel.Children.Add(buttons);
        buttons.HorizontalAlignment=HorizontalAlignment.Right;
        var sidebar=new Border{Background=Rail,Padding=new(20,36,16,20),Width=236,Child=steps};
        var wizard=Row(sidebar,new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        void Layout(double width)=>sidebar.Visibility=width<960?Visibility.Collapsed:Visibility.Visible;
        wizard.SizeChanged+=(_,e)=>Layout(e.NewSize.Width);
        Layout(ActualWidth>0?ActualWidth:Width);
        wizard.Background=CanvasBrush;
        Content=wizard;
        Fade(panel);
    }

    int settingsTab;
    void Settings()
    {
        const string path = @"Software\Microsoft\Windows\CurrentVersion\Run";
        using var key = Registry.CurrentUser.OpenSubKey(path);
        var choices=Line();
        string[] sections=[L("General"),L("Network"),L("Geo"),L("Desktop93"),L("Diagnostics"),"Сатира","Конфиденциальность","Персонализация"];
        for(int i=0;i<sections.Length;i++){
            int tab=i;
            choices.Children.Add(Btn(sections[i],()=>{settingsTab=tab;Go(10);},i==settingsTab));
        }
        Add(choices,Divider());
        if(settingsTab==7){Personalize();return;}
        if(settingsTab==6){Privacy();return;}
        if(settingsTab==5){SatireSettings();return;}
        if(settingsTab==1){if(!Network.Installed)Add(Driver());Add(Adapters());return;}
        if(settingsTab==2){Add(Database());return;}
        if(settingsTab==3){Add(Pair(WidgetOptions(),WidgetPreview(),1.45,890),PanelBuilder());return;}
        if(settingsTab==0){
        var startupCheck=Flag(L("AutoUpdate"),o.AutoUpdate,v=>o.AutoUpdate=v);
        updates.Add(()=>startupCheck.IsChecked=o.AutoUpdate);
        var releases=Card(Text(L("Updates"),18,Ink,true),Divider(),startupCheck,
            Live(()=>ReleaseUpdates.Status,14,Muted),Btn(L("UpdateCheck"),()=>_ = ReleaseUpdates.Check(o,Quit,true)));
        var cache=Card(Text("Кэш данных",18,Ink,true),Divider(),
            Flag("Хранить результаты запросов в ОЗУ",o.DataCache,v=>{o.DataCache=v;vm.history.Cache.Configure(o);}),
            Field("Лимит, МиБ (8–1024)",o.CacheMB,s=>{o.CacheMB=(int)Number(s,8,1024);vm.history.Cache.Configure(o);}),
            Live(()=>o.DataCache?$"Занято ≈ {vm.history.Cache.Bytes/1048576d:N2} из {o.CacheMB} МиБ   ·   Запросов: {vm.history.Cache.Count}   ·   Попаданий: {vm.history.Cache.Hits}":"Кэш отключён"),
            Text("Память расходуется по мере просмотра. Лимит относится только к сохранённым результатам. Сводки сайтов и календаря используют тот же лимит.",13,Muted),
            Btn("Очистить кэш",vm.ClearCache));
        var table=Card(Text(L("TableOptions"),18,Ink,true),Divider(),
            Flag(L("Compact"),o.Compact,v=>o.Compact=v),Flag(L("Flags"),o.Flags,v=>o.Flags=v),
            Text(L("ColumnTip"),13,Muted));
        var backup=Btn(L("VaultBackup"),async ()=>{
            try
            {
                var file=await Task.Run(()=>{engine.Flush();return Store.Backup();});
                MessageBox.Show(this,file,Title);
            }
            catch(Exception e){MessageBox.Show(this,e.Message,Title);}
        });
        var recovery=Btn("Восстановить…",()=>{
            var pick=new OpenFileDialog{Filter="SQLite|*.db",InitialDirectory=FileAt("backups")};
            if(pick.ShowDialog(this)!=true)return;
            if(MessageBox.Show(this,"РТН закроется. Подтвердите восстановление в следующем окне, затем запустите РТН снова. Продолжить?",Title,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            var psi=new ProcessStartInfo(Environment.ProcessPath!){UseShellExecute=false};
            psi.ArgumentList.Add("--restore-after");
            psi.ArgumentList.Add(CollectorHost.OwnerPid.ToString());
            psi.ArgumentList.Add(pick.FileName);
            Process.Start(psi)?.Dispose();
            Quit();
        });
        var system=Card(Text(L("Data"),18,Ink,true),Divider(),
            Flag(L("Preferences150"),key?.GetValue("RosTrafficMonitor")!=null,on=>{
                using var k=Registry.CurrentUser.CreateSubKey(path);
                if(on) k.SetValue("RosTrafficMonitor","\\\""+Environment.ProcessPath+"\\\" --tray");
                else k.DeleteValue("RosTrafficMonitor",false);
            }),
            Btn("Сроки хранения и конфиденциальность",()=>{settingsTab=6;Go(10);}),
            Line(backup,recovery),Line(Btn(L("Preferences152"),()=>Export(false)),Btn(L("Preferences153"),()=>Export(true))));
        var clear=Btn(L("Preferences154"),()=>{
            if(MessageBox.Show(L("Preferences155"),L("Preferences156"),MessageBoxButton.YesNo)==MessageBoxResult.Yes)
            {
                engine.Reset();vm.ClearCache();
                RewardBanner.Clear();
                notifications=new();
                notifications.Office.Reset();
                state=new();state.Save();Go(0);
            }
        });
        clear.Foreground=B(o.Light?"#A82840":"#FF9292");
        Add(Pair(Stack(Appearance(false),LimitOptions(),table,releases),Stack(system,cache,Card(Text(L("DangerZone"),17,Ink,true),
            Text(L("DangerDetails"),13,Muted),clear)),1,860));
        return;
        }
        if(!Network.Installed)Add(Driver());
        Add(Card(Text(L("Preferences157"), 18), Live(() => L("Preferences158", engine.QueueDepth, engine.Net.Lost, engine.Net.Dropped)+$"   ·   Лимит очереди {Network.Capacity:N0}   ·   Не принято {vm.Size(engine.Net.LostBytes)}"), Live(() => L("Preferences159", vm.Size(engine.Net.Seen), vm.Size(engine.Net.WindowsBytes), vm.Size(Environment.WorkingSet))), Text(L("Preferences160"), 13, Muted), Btn(L("Preferences161"), () => OpenUrl(Home)), Btn(L("Preferences162"), Quit)));
        var resources = Text("—");
        var allocations = Text("—");
        Add(Card(Text(L("ProcessMetrics"),18,Ink,true),resources,allocations,
            Live(()=>engine is WindowCollector peer?$"Сборщик {CollectorHost.OwnerPid} · {peer.WorkingSet/1048576d:N1} МиБ   /   Интерфейс {Environment.ProcessId} · {Environment.WorkingSet/1048576d:N1} МиБ":"Локальный тест",14,Accent),
            Text(L("SamplingNote"),13,Muted)));
        long start = Stopwatch.GetTimestamp(), previous = GC.GetTotalAllocatedBytes();
        using var current = Process.GetCurrentProcess();
        double cpu = current.TotalProcessorTime.TotalSeconds;
        updates.Add(() =>
        {
            long now = Stopwatch.GetTimestamp();
            double elapsed = Stopwatch.GetElapsedTime(start,now).TotalSeconds;
            if (elapsed < .5) return;
            using var process = Process.GetCurrentProcess();
            double seconds = process.TotalProcessorTime.TotalSeconds;
            long count = GC.GetTotalAllocatedBytes();
            resources.Text=L("MemoryInfo",process.WorkingSet64/1048576d,GC.GetTotalMemory(false)/1048576d,
                100*(seconds-cpu)/elapsed/Environment.ProcessorCount);
            allocations.Text=L("GcInfo",(count-previous)/1048576d/elapsed,GC.CollectionCount(2));
            (start,previous,cpu)=(now,count,seconds);
        });
    }

}
