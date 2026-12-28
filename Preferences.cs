using Microsoft.Win32;

namespace RTN;
partial class Shell
{
    CheckBox Flag(string label, bool value, Action<bool> save)
    {
        var check = new CheckBox
        {
            Content = Text(label,15),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            IsChecked = value,
            Margin = M(7),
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
            MinWidth = 118,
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
                await Task.Run(() => engine.Geo.Install(path));
                o.AutoGeo = path == null;
                if (auto != null)
                    auto.IsChecked = o.AutoGeo;
                o.Save();
                label.Text = L("Preferences123") + engine.Geo.Date;
            }
            catch (Exception e)
            {
                label.Text = e.Message;
            }
        }

        return Card(Text(L("Preferences124"), 18, Ink, true), Live(() => "DB-IP Country Lite   ·   " + engine.Geo.Date), Text(L("Preferences125"), 13, Muted), Line(Btn(L("Preferences126"), () => Update(null), true), Btn(L("Preferences127"), () =>
        {
            var d = new OpenFileDialog
            {
                Filter = "MaxMind DB|*.mmdb"
            };
            if (d.ShowDialog() == true)
                Update(d.FileName);
        }), Btn("IP Geolocation by DB-IP", () => OpenUrl("https://db-ip.com/"))), label, auto = Flag(L("Preferences128"), o.AutoGeo, x => o.AutoGeo = x));
    }

    Border Tariff() => Card(Text(L("Preferences129"), 18, Ink, true), Text(L("Preferences130"), 12, Muted), Line(Field(L("Preferences131"), o.Limit, s => o.Limit = Number(s, .001m)), Field(L("Preferences132"), o.Price, s => o.Price = Number(s)), Field(L("Preferences133"), o.Day, s => o.Day = (int)Number(s, 1, 31)), Field(L("Preferences134"), o.Budget, s => o.Budget = Number(s, .01m)), Field(L("Preferences135"), o.Video, s => o.Video = Number(s, .01m))), Line(Flag(L("Preferences136"), o.InOnly, v => o.InOnly = v), Flag(L("Preferences137"), o.Round, v => o.Round = v), Flag(L("Preferences138"), o.AllPaid, v => o.AllPaid = v)), Line(Field(L("Preferences139"), o.Thresholds, s =>
    {
        foreach (var part in s.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            Number(part, 1, 10000);
        o.Thresholds = s;
    }), Field(L("Preferences140"), o.Bell, s => o.Bell = Number(s, .01m))));
    Border Appearance(bool wizard) => Card(Text(L("Preferences141"), 18, Ink, true), Divider(), Stack(Flag(L("Preferences142"), o.Light, v =>
    {
        o.Light = v;
        Theme();
        if (wizard)
            Wizard(3);
        else
            Go(page);
    }), Flag(L("Preferences143"), o.Humor, v =>
    {
        o.Humor = v;
        if (!wizard)
            Go(page);
    }), Flag(L("Preferences144"), o.Binary, v => o.Binary = v), Flag(L("Desktop111"), o.Bits, v => o.Bits = v)));
    void Wizard(int step)
    {
        updates.Clear();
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
        panel.Margin=M(28);
        if (step == 0 && !Network.Installed)
            panel.Children.Add(Driver());
        panel.Children.Add(step switch
        {
            0 => Adapters(),
            1 => Database(),
            2 => Tariff(),
            _ => Appearance(true)});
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
        Content=Row(new Border{Background=Rail,Padding=new(20,36,16,20),Width=234,Child=steps},
            new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        Fade(panel);
    }

    int settingsTab;
    void Settings()
    {
        const string path = @"Software\Microsoft\Windows\CurrentVersion\Run";
        using var key = Registry.CurrentUser.OpenSubKey(path);
        var choices=Line();
        string[] sections=[L("General"),L("Network"),L("Geo"),L("Desktop93"),L("Diagnostics")];
        for(int i=0;i<sections.Length;i++){
            int tab=i;
            choices.Children.Add(Btn(sections[i],()=>{settingsTab=tab;Go(10);},i==settingsTab));
        }
        Add(choices,Divider());
        if(settingsTab==1){if(!Network.Installed)Add(Driver());Add(Adapters());return;}
        if(settingsTab==2){Add(Database());return;}
        if(settingsTab==3){Add(WidgetOptions());return;}
        if(settingsTab==0){
        var startupCheck = Flag(L("AutoUpdate"),o.AutoUpdate,v=>o.AutoUpdate=v);
        updates.Add(() => startupCheck.IsChecked = o.AutoUpdate);
        Add(Card(Text(L("Updates"),18,Ink,true), startupCheck,
            Live(()=>ReleaseUpdates.Status), Btn(L("UpdateCheck"),()=>_ = ReleaseUpdates.Check(o,Quit,true))));
        Add(Split(Appearance(false), Card(Text(L("Data"),18,Ink,true),Divider(),Flag(L("Preferences150"), key?.GetValue("RosTrafficMonitor") != null, on =>
        {
            using var k = Registry.CurrentUser.CreateSubKey(path);
            if (on)
                k.SetValue("RosTrafficMonitor", "\"" + Environment.ProcessPath + "\" --tray");
            else
                k.DeleteValue("RosTrafficMonitor", false);
        }), Field(L("Preferences151"), o.Keep, s => o.Keep = (int)Number(s, 0, 36500)), Line(Btn(L("Preferences152"), () => Export(false)), Btn(L("Preferences153"), () => Export(true)), Btn(L("Preferences154"), () =>
        {
            if (MessageBox.Show(L("Preferences155"), L("Preferences156"), MessageBoxButton.YesNo) == MessageBoxResult.Yes)
            {
                engine.Reset();
                notifications = new();
                state = new();
                state.Save();
                Go(0);
            }
        }))),.8));
        return;
        }
        if(!Network.Installed)Add(Driver());
        Add(Card(Text(L("Preferences157"), 18), Live(() => L("Preferences158", engine.Net.Queue.Reader.Count, engine.Net.Lost, engine.Net.Dropped)), Live(() => L("Preferences159", vm.Size(engine.Net.Seen), vm.Size(engine.Net.WindowsBytes), vm.Size(Environment.WorkingSet))), Text(L("Preferences160"), 13, Muted), Btn(L("Preferences161"), () => OpenUrl(Home)), Btn(L("Preferences162"), Quit)));
        var resources = Text("—");
        var allocations = Text("—");
        Add(Card(Text(L("ProcessMetrics"),18,Ink,true),resources,allocations,Text(L("SamplingNote"),13,Muted)));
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

    void Export(bool json)
    {
        var dlg = new SaveFileDialog
        {
            Filter = json ? "JSON|*.json" : "CSV|*.csv",
            FileName = "RTN-" + DateTime.Now.ToString("yyyyMMdd")
        };
        if (dlg.ShowDialog() != true)
            return;
        var (cut,hot)=engine.Window();
        using var archive=new Store(true);
        var rows = archive.Read(until:cut).Concat(hot).Select(r => new { Utc = DateTimeOffset.FromUnixTimeSeconds(r.K.T).UtcDateTime, Category = Neutral[r.Cat], r.K.Country, r.K.App, r.V.Down, r.V.Up });
        if (json)
        {
            using var output=File.Create(dlg.FileName);
            JsonSerializer.Serialize(output,rows);
        }
        else
            File.WriteAllLines(dlg.FileName, rows.Select(r => $"{r.Utc:O};{r.Category};{r.Country};\"{("=+-@".Contains(r.App.FirstOrDefault()) ? "'" : "") + r.App.Replace("\"", "\"\"")}\";{r.Down};{r.Up}").Prepend("UTC;Category;Country;App;Down;Up"), new System.Text.UTF8Encoding(true));
    }
}
