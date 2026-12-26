namespace RTN;
partial class Shell
{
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
            await engine.Geo.Install(FileAt("test.mmdb"));
        }

        await Task.Delay(2500);
        for (int i = 0; i <= 11; i++)
        {
            Go(i);
            UpdateLayout();
            await Task.Delay(650);
            Pulse();
            if (i == 0 || i == 3 || i == 6 || i == 10)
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

        o.Light = true;
        Theme();
        Go(0);
        await Task.Delay(1500);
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

        File.WriteAllBytes("work/sample.png", Render(0, true, false));
        Pdf("work/sample.pdf");
        File.AppendAllText("smoke.log", "PDF PNG widgets OK\n");
        Quit();
    }
}


