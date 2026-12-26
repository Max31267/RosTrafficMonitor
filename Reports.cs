using System.Windows.Media.Imaging;
using System.Text;

namespace RTN;
partial class Shell
{
    int slide;
    List<(string, string)> Slides()
    {
        var data = vm.Web;
        string Best(Func<Row, string> key, bool foreign = false) => data.Where(r => !foreign || r.Cat == 1).GroupBy(key).MaxBy(g => g.SumV().Total)?.Key ?? "—";
        var from = vm.Begin;
        var to = vm.Until;
        long prior = from - (to - from);
        if (vm.Period is 5 or 6)
            prior = Unix(Local(from).AddMonths(-1));
        if (vm.Period == 9)
            prior = Unix(Local(from).AddYears(-1));
        var previous = vm.S.History.Web().Between(prior, Math.Min(from, prior + (to - from))).SumV().Total;
        var peak = vm.S.Peak(from, to);
        return[(L("Charts21"), vm.Size(vm.Total.Total)), (vm.Categories[1], vm.Size(vm.Amount[1].Total)), (vm.Categories[0], vm.Size(vm.Amount[0].Total)), (o.Humor ? L("Reports163") : L("Reports164"), Best(r => Country(r.K.Country), true)), (L("Reports165"), Best(r => AppName(r.K.App))), (L("Reports166"), Best(r => AppName(r.K.App), true)), (L("Reports167"), Best(r => r.At.ToString("d"))), (L("Reports168"), Best(r => r.At.ToString("HH:00"))), (L("Reports169"), peak == 0 ? "—" : vm.SpeedText(peak)), (L("Reports170"), data.Where(r => r.Cat < 2).Select(r => r.K.Country).Distinct().Count().ToString()), (Pages[6], Pct(data.Index())), (L("Reports171"), o.Cost(vm.Foreign, from, to).ToString("N4") + " ₽"), (Pages[7], state.Won.Values.Count(t => Unix(t) >= from && Unix(t) < to).ToString()), (L("Reports172"), previous > 0 ? vm.Size(previous) + "  /  " + ((double)vm.Total.Total / previous - 1).ToString("+0.0%;-0.0%;0%") : L("Charts45"))];
    }

    Grid Poster(int i, int w, int h)
    {
        var slideData = Slides()[i];
        var bg=B("#13191C");
        var g = new Grid
        {
            Width = w,
            Height = h,
            Background = bg
        };
        var motif=new Canvas{Width=w,Height=h,ClipToBounds=true};
        for(int j=0;j<14;j++)
        {
            double radius=Math.Min(w,h)*(.19+j*.03);
            var circle=new System.Windows.Shapes.Ellipse{Width=radius*2,Height=radius*2,Stroke=B(colors[i%4]),
                StrokeThickness=j==i?10:2,Opacity=j==i?.65:.16};
            Canvas.SetLeft(circle,w-radius);Canvas.SetTop(circle,h-radius);
            motif.Children.Add(circle);
        }
        g.Children.Add(motif);
        var s = Stack(new Image{Source=Brand(),Width=96,Height=96,HorizontalAlignment=HorizontalAlignment.Left,Margin=new(0,0,0,36)},Text(L("Reports173") + (i + 1).ToString("00") + "    •    14", 32, Brushes.White, true), Text((vm.Begin == 0 ? L("Charts38") : Local(vm.Begin).ToString("d")) + "   —   " + Local(vm.Until - 1).ToString("d"), 30, Brushes.LightGray), Text("\n" + slideData.Item1, 52, Brushes.White), Text(slideData.Item2, Math.Min(120, w * 1.35 / Math.Max(1, slideData.Item2.Length)), B(colors[i % 4]), true), Text(L("Reports174"), 24, Brushes.White));
        s.Margin = new Thickness(80,40,120,40);
        s.VerticalAlignment = VerticalAlignment.Center;
        g.Children.Add(s);
        return g;
    }

    public byte[] Render(int i, bool vertical, bool jpg)
    {
        int w = vertical ? 1080 : 1920, h = vertical ? 1920 : 1080;
        var g = Poster(i, w, h);
        g.Measure(new Size(w, h));
        g.Arrange(new Rect(0, 0, w, h));
        g.UpdateLayout();
        var bitmap = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(g);
        BitmapEncoder encoder = jpg ? new JpegBitmapEncoder
        {
            QualityLevel = 93
        }

        : new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var output = new MemoryStream();
        encoder.Save(output);
        return output.ToArray();
    }

    public void Pdf(string file)
    {
        using var stream = File.Create(file);
        var offsets = new List<long>();
        void Write(string s) => stream.Write(Encoding.ASCII.GetBytes(s));
        void Obj(string s)
        {
            offsets.Add(stream.Position);
            Write($"{offsets.Count} 0 obj\n{s}\nendobj\n");
        }

        Write("%PDF-1.4\n");
        Obj("<< /Type /Catalog /Pages 2 0 R >>");
        Obj("<< /Type /Pages /Count 14 /Kids [" + string.Join(" ", Enumerable.Range(0, 14).Select(i => $"{3 + 3 * i} 0 R")) + "] >>");
        for (int i = 0; i < 14; i++)
        {
            int id = 3 + i * 3;
            Obj($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 960 540] /Resources << /XObject << /Img {id + 2} 0 R >> >> /Contents {id + 1} 0 R >>");
            string ops = "q 960 0 0 540 0 0 cm /Img Do Q";
            Obj($"<< /Length {ops.Length} >>\nstream\n{ops}\nendstream");
            byte[] data = Render(i, false, true);
            offsets.Add(stream.Position);
            Write($"{id + 2} 0 obj\n<< /Type /XObject /Subtype /Image /Width 1920 /Height 1080 /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {data.Length} >>\nstream\n");
            stream.Write(data);
            Write("\nendstream\nendobj\n");
        }

        long start = stream.Position;
        Write($"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n");
        foreach (long x in offsets)
            Write($"{x:0000000000} 00000 n \n");
        Write($"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R >>\nstartxref\n{start}\n%%EOF\n");
    }

    void Report()
    {
        void Save(bool pdf, bool vertical)
        {
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Filter = pdf ? "PDF|*.pdf" : "PNG|*.png",
                FileName = "RTN-" + (slide + 1)
            };
            if (dlg.ShowDialog() != true)
                return;
            if (pdf)
                Pdf(dlg.FileName);
            else
                File.WriteAllBytes(dlg.FileName, Render(slide, vertical, false));
        }

        var view = new Viewbox
        {
            Child = Poster(slide, 1920, 1080),
            MaxHeight = 480
        };
        void Move(int step)
        {
            slide = (slide + step + 14) % 14;
            view.Child = Poster(slide, 1920, 1080);
            Fade(view);
        }

        Add(view, Line(Btn(L("Preferences147"), () => Move(-1)), Btn(L("Reports175"), () => Move(1), true), Btn("PNG 1080×1920", () => Save(false, true)), Btn("PNG 1920×1080", () => Save(false, false)), Btn(L("Reports176"), () => Save(true, false))));
    }
}
