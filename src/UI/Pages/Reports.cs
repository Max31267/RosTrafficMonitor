using System.Windows.Media.Imaging;
using System.Text;

namespace RTN;
partial class Shell
{
    int slide;
    List<(string,string)>? reportCards;
    string reportDates="";
    List<(string,string)> Cards=>reportCards??=Slides();
    List<(string, string)> Slides()
    {
        var data = vm.Web;
        string Best(Func<Row, string> key, bool foreign = false) => data.Where(r => !foreign || r.Cat == 1).GroupBy(key).MaxBy(g => g.SumV().Total)?.Key ?? "—";
        var from = vm.Begin;
        var to = vm.Until;
        var previous=vm.Previous;
        var peak = vm.S.Peak(from, to);
        reportDates=(from==0?L("Charts38"):Local(from).ToString("d"))+"   —   "+Local(to-1).ToString("d");
        List<(string,string)> cards=[(L("Charts21"), vm.Size(vm.Total.Total)), (vm.Categories[1], vm.Size(vm.Amount[1].Total)), (vm.Categories[0], vm.Size(vm.Amount[0].Total)), (o.Humor ? L("Reports163") : L("Reports164"), Best(r => Country(r.K.Country), true)), (L("Reports165"), Best(r => AppName(r.K.App))), (L("Reports166"), Best(r => AppName(r.K.App), true)), (L("Reports167"), Best(r => r.At.ToString("d"))), (L("Reports168"), Best(r => r.At.ToString("HH:00"))), (L("Reports169"), peak == 0 ? "—" : vm.SpeedText(peak)), (L("Reports170"), data.Where(r => r.Cat < 2).Select(r => r.K.Country).Distinct().Count().ToString()), (Pages[6], Pct(data.Index())), (L("Reports171"), vm.PeriodCost().ToString("N4") + " ₽"), (Pages[7], state.Won.Values.Count(t => Unix(t) >= from && Unix(t) < to).ToString()), (L("Reports172"), previous > 0 ? vm.Size(previous) + "  /  " + ((double)vm.Total.Total / previous - 1).ToString("+0.0%;-0.0%;0%") : L("Charts45"))];
        var first=from==0?vm.S.Totals.Past.FirstOrDefault().Key:Local(from).Date;
        var last=Local(to-1).Date;
        if(first==default)first=last;
        if(vm.Period is 0 or 1)
            cards.Add(("Лицевой счёт","Выберите полные дни"));
        else if(o.Contracts.Count==0)
            cards.Add(("Лицевой счёт","Тариф ещё не назначен"));
        else
        {
            var allocation=new Dictionary<DateTime,(decimal PerGb,bool Incoming)>();
            var b=Economy.Calculate(o,vm.S,first,last,perDay:allocation);
            cards.Add(("По тарифам"+(b.Partial?" • неполный период":""),$"{b.Sum:N2} ₽"));
            cards.Add(("Бесплатно / платно, ГБ",$"{b.Usage-b.Paid:N3} / {b.Paid:N3}"));
            cards.Add((o.Level>0?"Квитанция • к воображаемой оплате":"Квитанция • модель",$"{b.Units:N3} ГБ   ·   {b.Sum:N2} ₽"));
            decimal Contribution(Row row)
            {
                var daily=allocation.GetValueOrDefault(row.At.Date);
                return daily.PerGb*(daily.Incoming?row.V.Down:row.V.Total)/1e9m;
            }
            foreach(var g in data.Where(r=>r.Cat==1).GroupBy(r=>r.K.App)
                .Select(g=>(app:g.Key,cost:g.Sum(Contribution))).Where(x=>x.cost>0)
                .OrderByDescending(x=>x.cost).Take(3))
                cards.Add(("Оценка по доле за каждый день",AppName(g.app)+$"   ≈ {g.cost:N2} ₽"));
        }
        var record=data.GroupBy(r=>r.At.Date).OrderByDescending(g=>g.SumV().Total).FirstOrDefault();
        if(record!=null)cards.Add(($"Рекорд периода • {record.Key:d}",vm.Size(record.SumV().Total)));
        if(o.Level>0 && vm.Total.Total>0)
            cards.Add(("Заключение ведомства",(o.Level,vm.Amount[1].Total>vm.Amount[0].Total) switch {
                (3,true)=>"Паспорт у пакетов изъять!",(3,false)=>"Граница на замке. Ключ у нас.",
                (2,true)=>"Импорт обошёл план",(2,false)=>"Пакеты остались дома",
                (_,true)=>"Зарубежный уклон",_=>"Домашний уклон"}));
        return cards;
    }

    Grid Poster(int i, int w, int h)
    {
        var slideData = Cards[i];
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
        // A vector value stays legible when the preview is scaled down.
        var typeface=new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
        var value=new FormattedText(slideData.Item2,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
            typeface,120,Brushes.White,1);
        var figure=new System.Windows.Shapes.Path{Data=value.BuildGeometry(new Point()),Fill=B(colors[i%4])};
        var fit=new Viewbox{Child=figure,Height=156,MaxWidth=w-225,StretchDirection=StretchDirection.DownOnly,
            HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(6,0,6,12)};
        var s=Stack(new Image{Source=Brand(),Width=96,Height=96,HorizontalAlignment=HorizontalAlignment.Left,Margin=new(0,0,0,36)},
            Text(L("Reports173") + (i + 1).ToString("00") + "    •    "+Cards.Count,32,Brushes.White,true),
            Text(reportDates,30,Brushes.LightGray),
            Text("\n"+slideData.Item1,38,Brushes.White),fit,Text(L("Reports174"),24,Brushes.White));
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
        Obj("<< /Type /Pages /Count " + Cards.Count + " /Kids [" + string.Join(" ", Enumerable.Range(0, Cards.Count).Select(i => $"{3 + 3 * i} 0 R")) + "] >>");
        for (int i = 0; i < Cards.Count; i++)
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

        reportCards=Slides();
        slide=Math.Min(slide,Cards.Count-1);
        var view=new Viewbox{Child=Poster(slide,1920,1080),Stretch=Stretch.Uniform};
        var counter=Text("",14,Accent,true);
        var list=Stack();
        var buttons=new List<Button>();
        var slides=Cards;
        void SelectSlide(int target)
        {
            slide=(target+slides.Count)%slides.Count;
            counter.Text=L("ReportCard",slide+1,slides.Count);
            view.Child=Poster(slide,1920,1080);
            for(int i=0;i<buttons.Count;i++)
            {
                buttons[i].Background=i==slide?SelectedBrush:Brushes.Transparent;
                buttons[i].BorderBrush=i==slide?Accent:Brushes.Transparent;
            }
            Fade(view);
        }
        for(int i=0;i<slides.Count;i++)
        {
            var id=i;
            var b=Btn("",()=>SelectSlide(id));
            b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            b.Margin=M(1);
            b.Padding=new(7,2,7,2);
            b.Content=Stack(Text(slides[i].Item1,13,Muted),Text(slides[i].Item2,16,Ink,true));
            buttons.Add(b);
            list.Children.Add(b);
        }
        SelectSlide(slide);
        void Full()
        {
            var screen=new Window{WindowStyle=WindowStyle.None,WindowState=WindowState.Maximized,Background=Brushes.Black,Owner=this};
            var image=new Viewbox{Child=Poster(slide,1920,1080)};
            screen.Content=image;
            screen.KeyDown+=(_,e)=>{
                if(e.Key==System.Windows.Input.Key.Escape){screen.Close();return;}
                int direction=e.Key switch {System.Windows.Input.Key.Left=>-1,System.Windows.Input.Key.Right=>1,_=>0};
                SelectSlide(slide+direction);
                image.Child=Poster(slide,1920,1080);
            };
            screen.MouseLeftButtonDown+=(_,_)=>screen.Close();
            screen.ShowDialog();
        }
        var actions=Line(Btn("‹ "+L("Preferences147"),()=>SelectSlide(slide-1)),counter,Btn(L("Reports175")+" ›",()=>SelectSlide(slide+1),true));
        actions.Children.Add(Btn("На весь экран · ← → Esc",Full));
        Add(Line(Btn("День",()=>PeriodReport(2)),Btn("7 дней",()=>PeriodReport(4)),Btn("Месяц",()=>PeriodReport(5)),Btn("Год",()=>PeriodReport(9)),Btn("Обновить",()=>Go(8))));
        void PeriodReport(int p){vm.Period=p;slide=0;Go(8);}
        var gallery=Pane(Bottom(actions,view,Line(Btn("PNG 1080×1920",()=>Save(false,true)),Btn("PNG 1920×1080",()=>Save(false,false)),Btn(L("Reports176"),()=>Save(true,false)))));
        var chooser=Pane(Bottom(Text(L("ReportSlides"),17,Ink,true),new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}));
        body.MinimumForWidth=w=>w<930?820:460;
        Fill(Pair(gallery,chooser,2.25,930),460,1500);
    }
}
