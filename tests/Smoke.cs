namespace RTN;
partial class Shell
{
    static IEnumerable<T> Descendants<T>(DependencyObject root) where T:DependencyObject
    {
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
        {
            var child=VisualTreeHelper.GetChild(root,i);
            if(child is T match)yield return match;
            foreach(var next in Descendants<T>(child)) yield return next;
        }
    }

    public async Task Smoke()
    {
        Directory.CreateDirectory("work");
        File.WriteAllText("smoke.log", "start\n");
        for (int i = 0; i < 4; i++)
        {
            Wizard(i);
            UpdateLayout();
            await Task.Delay(150);
        }

        o.Configured = true;
        o.Quiet = true;
        engine.Pause(false);
        if (File.Exists("test.zip"))
        {
            using (var z = new System.IO.Compression.GZipStream(File.OpenRead("test.zip"), System.IO.Compression.CompressionMode.Decompress))
            using (var f = File.Create(FileAt("test.mmdb")))
                z.CopyTo(f);
            await engine.InstallGeo(FileAt("test.mmdb"),default);
        }

        await Task.Delay(2500);
        for (int i = 0; i <= 11; i++)
        {
            Go(i);
            UpdateLayout();
            await Task.Delay(650);
            Pulse();UpdateLayout();await Task.Delay(130);
            if(i is 0 or 1 or 2 or 4 or 11)
            {
                var expander=Descendants<Expander>(body).First(e=>e.Header?.ToString()?.StartsWith(L("FilterHeader"))==true);
                expander.IsExpanded=true;
                UpdateLayout();
                var toggle=((WrapPanel)((StackPanel)expander.Content).Children[3]).Children.OfType<CheckBox>().Last();
                var key=i switch{0=>"overview",1=>"apps",2=>"countries",4=>"history",_=>"sites"};
                var previous=PreferencesFor(key).Hidden.ToHashSet();
                var provider=new System.Windows.Automation.Peers.CheckBoxAutomationPeer(toggle);
                ((System.Windows.Automation.Provider.IToggleProvider)provider).Toggle();
                UpdateLayout();
                if(Load<Options>("settings.json").Tables[key].Hidden.SetEquals(previous))throw new Exception("Save "+key);
                ((System.Windows.Automation.Provider.IToggleProvider)provider).Toggle();
                if(!Load<Options>("settings.json").Tables[key].Hidden.SetEquals(previous))throw new Exception("Restore "+key);
                if(i==1)
                {
                    var table=Descendants<DataGrid>(body).Single();
                    var status=table.Columns.OfType<DataGridTextColumn>().Single(c=>c.SortMemberPath=="Status");
                    var probe=new TextBlock {Style=status.ElementStyle,Text=L("Tables315"),FontSize=14};
                    probe.Measure(new Size(status.MinWidth-32,double.PositiveInfinity));
                    if(probe.DesiredSize.Height<35||!double.IsNaN(table.RowHeight))throw new Exception("Status wrapping");
                }
                expander.IsExpanded=false;
                UpdateLayout();
            }
            if (i != 11 && i != 4)
            {
                var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap((int)ActualWidth, (int)ActualHeight, 96, 96, PixelFormats.Pbgra32);
                bmp.Render(this);
                var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
                png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
                using var fs = File.Create("work/view" + i + ".png");
                png.Save(fs);
            }

            File.AppendAllText("smoke.log", i + " OK\n");
        }

        for(settingsTab=0;settingsTab<5;settingsTab++){Go(10);UpdateLayout();await Task.Delay(120);}
        settingsTab=0;
        Width=940;
        o.Humor=false;
        o.Light = true;
        Theme();
        Go(0);
        await Task.Delay(1500);
        var small = new System.Windows.Media.Imaging.RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);
        small.Render(this);
        var file = new System.Windows.Media.Imaging.PngBitmapEncoder();
        file.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(small));
        using(var target=File.Create("work/view12.png"))file.Save(target);
        for(int i=0;i<=11;i++){Go(i);UpdateLayout();await Task.Delay(150);}
        File.AppendAllText("smoke.log","Light / narrow / neutral / settings OK\n");
        foreach (int i in new[]
        {
            0,
            1,
            2
        }

        )
        {
            o.Widget = i;
            ToggleWidget();
            await Task.Delay(200);
            ToggleWidget();
        }

        Go(8);
        for(int i=0;vm.Loading && i<100;i++){await Task.Delay(50);Pulse();}
        if(vm.Loading)throw new Exception("Report data timeout");
        File.WriteAllBytes("work/sample.png", Render(0, true, false));
        Pdf("work/sample.pdf");
        Hide();
        await Task.Delay(3500);
        using (var process = Process.GetCurrentProcess())
        {
            var baseline = engine.Net.Seen;
            var time = process.TotalProcessorTime;
            var start = Stopwatch.StartNew();
            await Task.Delay(12000);
            process.Refresh();
            File.AppendAllText("smoke.log", $"Tray CPU {(process.TotalProcessorTime - time).TotalSeconds * 100 / Environment.ProcessorCount / start.Elapsed.TotalSeconds:F3}% WS {process.WorkingSet64 / 1048576d:F1} MiB IP {engine.Net.Seen-baseline}\n");
        }

        File.AppendAllText("smoke.log", "PDF PNG widgets OK\n");
        Quit();
    }
}


