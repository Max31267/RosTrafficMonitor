namespace RTN;
partial class Shell
{
    int interval, dir;
    Grid Ring(Func<Row[]> get, double height = 224, bool live = true)
    {
        var g = new Grid
        {
            Height = height
        };
        var pie = new TrafficRing([Tone(0),Tone(1),Tone(2),Rule]);
        var label = Text("", height / 10, Ink, true);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        void Tick()
        {
            var rows = get();
            long total = rows.SumV().Total;
            pie.Set(rows,vm.Size);
            label.Text = vm.Size(total);
        }

        Tick();
        if (live)
            updates.Add(Tick);
        g.Children.Add(pie);
        g.Children.Add(label);
        return g;
    }

    TrafficPlot Plot(string[] names, double[][] data, double height = 190, string[]? labels = null) =>
        new(names,data,labels,[Tone(0),Tone(1),Tone(2)],Muted,Rule){Height=height};

    UIElement SpeedGraph()
    {
        int span = new[]
        {
            60,
            300,
            900,
            3600,
            86400
        }[interval], step = span == 86400 ? 300 : Math.Max(1, span / 150), count = span / step;
        var chart = Plot(Neutral[..3], [[], [], []],double.NaN);
        chart.MinHeight=120;
        void Refresh()
        {
            var data = new[]
            {
                new double[count],
                new double[count],
                new double[count]
            };
            long end = vm.S.Time, first = end - span + 1;
            void Put(long t, int i, long v)
            {
                if (t >= first && t <= end)
                    data[i][(t - first) / step] += vm.Scale(v) / step;
            }

            if (span == 86400)
                foreach (var row in vm.Chart.Where(r => r.Cat < 3))
                    Put(row.K.T, row.Cat, row.V.Select(dir));
            else
                foreach (var s in vm.S.Line.Recent(first))
                    for (int i = 0; i < 3; i++)
                        Put(s.Time, i, s.Values[i].Select(dir));
            chart.Set(data);
        }

        Refresh();
        updates.Add(Refresh);
        var controls=Line(Pick([L("Charts14"),L("Charts15"),L("Charts16"),L("Charts17"),L("Charts18")],interval,i=>{interval=i;Go(0);}),
            Pick([L("Atlas2"),L("Atlas3"),L("Atlas4")],dir,i=>{dir=i;Go(0);}));
        UIElement Speed(bool down)
        {
            var value=Live(()=>vm.SpeedText(down?vm.Rate.Down:vm.Rate.Up),24,Ink,true);
            return Stack(Row(Glyph(down?0xe896:0xe898,Accent),Text(L(down?"Download":"Upload"),13,Muted)),value);
        }
        var legend=Line(Text("●  "+L("Charts19"),13,Tone(0)),Text("●  "+L("Charts20"),13,Tone(1)),Text("●  "+Neutral[2],13,Tone(2)));
        var title=Line(Text(L("Charts13"),18,Ink,true),controls);
        var head=Stack(title,Split(Speed(true),Speed(false)));
        var foot=Line(legend,Live(()=>Local(vm.S.Time-span).ToString("HH:mm:ss")+"  —  "+Local(vm.S.Time).ToString("HH:mm:ss"),12,Muted));
        return Pane(Bottom(head,chart,foot));
    }

    void Overview()
    {
        if(!Network.Installed) Add(Driver());
        if(o.Level==3) Add(BureauStrip());
        foreach(var block in o.Blocks)
        {
            if(o.Hidden.Contains(block))continue;
            switch(block)
            {
                case 0:
                {
                    var peak=Metric(L("Peak"),0xe9d9,()=>(vm.Period==1 && vm.S.Session>vm.Begin ? "≈ " : "")+vm.SpeedText(vm.S.Peak(vm.Begin,vm.Until)),Tone(3));
                    var volume=Metric(L("Charts21"),0xe774,()=>vm.Size(vm.Total.Total),Accent);
                    var down=Metric(L("Received"),0xe896,()=>vm.Size(vm.Total.Down),Accent);
                    var up=Metric(L("Sent"),0xe898,()=>vm.Size(vm.Total.Up),Tone(1));
                    Add(new Reflow(0,2,[Split(volume,down),Split(up,peak)],900));
                    break;
                }
                case 1:
                {
                    var tariff=Stack(Ends(Text(L("LimitsShort"),17,Ink,true),Btn(L("Charts25"),()=>Go(5))),
                        Live(()=>L("Charts23",vm.Used,o.Limit),26,Ink,true),
                        Bar(()=>(double)vm.Percent,colors[1]),
                        Live(()=>o.AllPaid ? L("PaidReference",vm.Percent) : L("Charts24",vm.Percent,vm.Remaining),14,Muted),Divider(),
                        Text(Debt,16,Ink,true),CostDisplay(),
                        Live(()=>L("Charts31",o.Charge(vm.Used+vm.Current*60)-vm.Cost),13,Muted),
                        Text(L("Charts32"),12,Muted));
                    tariff.VerticalAlignment=VerticalAlignment.Center;
                    var upper=Pair(SpeedGraph(),Pane(tariff,true),1.85,940);
                    body.MinimumForWidth=width=>width<940?752:376;
                    Fill(upper,376,960);
                    break;
                }
                case 2:
                {
                    var prefs=PreferencesFor("overview");
                    var lines=new List<Grid>();
                    Grid Breakdown(int i)
                    {
                        var row=new Grid();
                        foreach(double part in new[]{2.1,1.05,1.05,1.1,.85})
                            row.ColumnDefinitions.Add(new(){Width=new(part,GridUnitType.Star)});
                        void Cell(int col,TextBlock text)
                        {
                            if(col!=0)text.TextAlignment=TextAlignment.Right;
                            Grid.SetColumn(text,col);row.Children.Add(text);
                        }
                        if(i<0){
                            string[] titles=["Transfer","Received","Sent","All","Share"];
                            for(int c=0;c<5;c++)Cell(c,Text(L(titles[c]),13,Muted,true));
                        }else{
                            var label=Text("●  "+vm.Categories[i],14,Tone(i),true);
                            label.ToolTip=Neutral[i];
                            Cell(0,label);
                            Cell(1,Live(()=>vm.Size(vm.Amount[i].Down),14));
                            Cell(2,Live(()=>vm.Size(vm.Amount[i].Up),14));
                            Cell(3,Live(()=>vm.Size(vm.Amount[i].Total),14,Ink,true));
                            Cell(4,Live(()=>i==3?"—":Pct(Stats.Share(vm.Amount[i].Total,vm.Total.Total)),14,Muted));
                        }
                        lines.Add(row);row.Margin=new(0,4,0,4);
                        return row;
                    }
                    var ring=Ring(()=>vm.Web,146);
                    ring.Width=158;
                    var share=Stack(Text(L("ShareAbroad"),14,Muted),
                        Live(()=>Pct(Stats.Share(vm.Amount[1].Total,vm.Total.Total)),26,Tone(1),true),
                        Text(L("Charts54"),14,Muted),
                        Live(()=>Pct(vm.Web.Index()),22,Ink,true));
                    var summary=Row(ring,share);
                    var rows=Stack(Breakdown(-1),Divider(),Breakdown(0),Breakdown(1),Breakdown(2),Breakdown(3));
                    rows.VerticalAlignment=VerticalAlignment.Center;
                    var breakdown=Pair(summary,rows,.48,1080);
                    var fields=new List<(string,string,Action<bool>)>();
                    foreach(var (id,col) in new[]{("Received",1),("Sent",2),("All",3),("Share",4)})
                        fields.Add((id,L(id),visible=>{
                            foreach(var line in lines){
                                line.ColumnDefinitions[col].Width=visible?new GridLength(col==4?.85:col==3?1.1:1.05,GridUnitType.Star):new GridLength(0);
                                line.Children[col].Visibility=visible?Visibility.Visible:Visibility.Collapsed;
                            }
                        }));
                    var empty=Text(L("NoMatches"),14,Muted);
                    rows.Children.Add(empty);
                    void FilterRows(){
                        int count=0;
                        for(int i=0;i<4;i++){
                            var v=vm.Amount[i];
                            bool show=prefs.Match(v.Down,v.Up,vm.Speed[i].Total,i!=2,i==1?v.Total:0);
                            if(show) count++;
                            lines[i+1].Visibility=show?Visibility.Visible:Visibility.Collapsed;
                        }
                        empty.Visibility=count==0?Visibility.Visible:Visibility.Collapsed;
                    }
                    updates.Add(FilterRows);
                    Add(Card(breakdown,Filters("overview",fields,FilterRows)));
                    break;
                }
                case 3:
                {
                    Add(Tiles(370,3,Leaders(2),Leaders(1),Leaders(11)));
                    break;
                }
                case 4:
                {
                    var details=Stack();
                    for(int i=0;i<4;i++){
                        int j=i;
                        details.Children.Add(Stack(Text(vm.Categories[j],15,Tone(j),true),
                            Live(()=>vm.Both(vm.Speed[j])+"     "+L("Charts29")+vm.SpeedText(vm.Amount[j].Total/Math.Max(1,vm.S.Active(vm.Begin,vm.Until)))+L("Charts30")+vm.SpeedText(vm.S.Peak(vm.Begin,vm.Until,j)),14,Muted)));
                    }
                    Add(new Expander{Header=L("Other"),Content=details,Margin=M(6)});
                    break;
                }
            }
        }
    }

    TextBlock CostDisplay()
    {
        var value = Text("", 30, Accent, true);
        decimal last = -1;
        void Update()
        {
            if (last == vm.Cost)
                return;
            last = vm.Cost;
            value.Text = $"{last:N2} ₽";
            var t = new TranslateTransform();
            value.RenderTransform = t;
            t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(7, 0, TimeSpan.FromMilliseconds(280)));
        }

        updates.Add(Update);
        Update();
        return value;
    }

    void Limits()
    {
        var plan=Stack(Caption(L("LimitsShort")),
            Live(()=>L(o.AllPaid?"PaidPeriod":"Charts33",vm.Start,vm.End.AddDays(-1),vm.Used,o.Limit,vm.Percent),18,Ink,true),
            Bar(()=>(double)vm.Percent,colors[1]),
            Live(()=>o.AllPaid?L("PaidTraffic",vm.Used):L("Charts34",vm.Remaining,Math.Max(0,vm.Used-o.Limit)),14,Muted));
        var bill=Stack(Caption(Debt),CostDisplay(),Live(()=>L("Charts31",o.Charge(vm.Used+vm.Current*60)-vm.Cost),14,Muted),Text(L("Charts32"),12,Muted));
        Add(Pane(Pair(plan,bill,1.35,750),true));
        var totals=Stack(Text(L("Charges"),18,Ink,true));
        string[] labels=[L("Charts35"),L("Charts36"),L("Charts37"),L("Charts38")];
        for(int i=0;i<4;i++)
        {
            int k=i;
            long StartOfPeriod()=>k switch {0=>vm.S.Session,1=>Unix(DateTime.Today),
                2=>Unix(new DateTime(DateTime.Today.Year,DateTime.Today.Month,1)),_=>0};
            totals.Children.Add(Divider());
            totals.Children.Add(Ends(Text(labels[k],14,Muted),
                Live(()=>vm.Billing.Cost(o,vm.S,StartOfPeriod(),vm.S.Time+1).ToString("N2")+" ₽",16,Ink,true)));
        }
        totals.Children.Add(Text(L("Charts39"),12,Muted));
        var forecast=Card(Text(o.Humor?L("Charts40"):L("Charts41"),18,Ink,true),
            Divider(),Live(()=>L("Charts42")+vm.BudgetEnd(vm.Current)),
            Live(()=>L("Charts43")+vm.BudgetEnd(vm.Average)),
            Live(()=>o.AllPaid?"":L("Charts44")+vm.Eta(vm.Remaining,vm.Average)),
            Live(()=>vm.Average<0?L("ForecastPending"):L("Charts46",vm.Forecast,o.Charge(vm.Forecast),12*o.Charge(vm.Average*2629800)),16,Accent,true),
            Live(()=>{
                if(o.AllPaid)return "";
                decimal day=vm.Remaining*86400/Math.Max(1,Unix(vm.End)-vm.S.Time);
                return L("Charts47",day,day*8000/o.Video/60,o.Video);
            }),Live(()=>$"Покрытие за 7 дней {vm.S.Totals.Covered/604800m:P1} · прогноз по календарному темпу, пропуски могут занизить оценку",12,Muted));
        Add(Pair(Card(totals),forecast,.8),Tariff());
        Accounts();
    }

    int indexUnit=-1;
    readonly Stack<(int period,DateTime from,DateTime to,int unit)> indexTrail=new();
    void IndexPage()
    {
        var dial = new Canvas { Width=360, Height=204, HorizontalAlignment=HorizontalAlignment.Center };
        Point At(double percent,double radius)
        {
            double angle = percent * Math.PI / 100;
            return new Point(180-radius*Math.Cos(angle),180-radius*Math.Sin(angle));
        }
        void Arc(double start,double end,string color)
        {
            var figure = new PathFigure { StartPoint=At(start,151), IsFilled=false };
            figure.Segments.Add(new ArcSegment(At(end,151),new Size(151,151),0,false,SweepDirection.Clockwise,true));
            dial.Children.Add(new System.Windows.Shapes.Path {
                Data=new PathGeometry([figure]),Stroke=B(color),StrokeThickness=16,
                StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round });
        }
        Arc(0,42.8,colors[1]);
        Arc(47.2,52.8,colors[2]);
        Arc(57.2,100,colors[0]);
        for(int i=0;i<=100;i+=5)
        {
            bool major=i%25==0;
            var a=At(i,136);var b=At(i,major?124:130);
            dial.Children.Add(new System.Windows.Shapes.Line {X1=a.X,Y1=a.Y,X2=b.X,Y2=b.Y,Stroke=major?Ink:Muted,StrokeThickness=major?2:1});
            if(!major)continue;
            var pos=At(i,105);
            var label=Text(i.ToString(),14,Muted,true);
            label.Width=42;label.Margin=M(0);label.TextAlignment=TextAlignment.Center;
            Canvas.SetLeft(label,pos.X-21);Canvas.SetTop(label,pos.Y-10);dial.Children.Add(label);
        }
        var rotation=new RotateTransform(0,180,180);
        var needle=new System.Windows.Shapes.Path {
            Data=Geometry.Parse("M 96,180 L 180,174 L 185,180 L 180,186 Z"),
            Fill=Ink,RenderTransform=rotation };
        dial.Children.Add(needle);
        var hub=new System.Windows.Shapes.Ellipse{Width=22,Height=22,Fill=PanelBrush,Stroke=Ink,StrokeThickness=5};
        Canvas.SetLeft(hub,169);Canvas.SetTop(hub,169);dial.Children.Add(hub);
        double? previous=null;
        void Update()
        {
            var x=vm.Web.Index();
            needle.Visibility=x==null?Visibility.Hidden:Visibility.Visible;
            if(previous==x)return;
            previous=x;
            var animation=new DoubleAnimation(rotation.Angle,x.GetValueOrDefault()*1.8,TimeSpan.FromMilliseconds(380))
                { EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut} };
            rotation.BeginAnimation(RotateTransform.AngleProperty,animation);
        }
        Update();updates.Add(Update);
        var percent=Live(()=>vm.Loading && vm.Total.Total==0?L("WaitingForData"):Pct(vm.Web.Index()),36,Accent,true);
        percent.TextAlignment=TextAlignment.Center;
        var rank=Live(()=>o.Humor && vm.Web.Index() is double x ? Rank(x) : L("Charts54"),18,Ink,true);
        rank.TextAlignment=TextAlignment.Center;
        var gauge=Stack(new Viewbox{Child=dial,StretchDirection=StretchDirection.DownOnly,Height=204},percent,rank);
        var month=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1);
        UIElement Metric(string title,Func<double?> read)=>Stack(Text(title.Trim(),14,Muted),Live(()=>Pct(read()),18,Ink,true));
        IEnumerable<double?> Daily()=>vm.S.Totals.Past.Select(x=>x.Value.Index).Append(vm.S.Totals.Today.Index);
        double? PriorMonth()
        {
            long ru=0,abroad=0;
            foreach(var (date,totals) in vm.S.Totals.Past)
                if (date>=month.AddMonths(-1) && date<month) { ru+=totals.Ru.Total; abroad+=totals.Abroad.Total; }
            return ru+abroad==0?null:Stats.Share(ru,ru+abroad);
        }
        var summary=Stack(Text(L("Charts49"),17,Ink,true),Divider(),
            Split(Stack(Text(L("Charts19"),14,Muted),Live(()=>vm.Size(vm.Amount[0].Total),21,Tone(0),true)),
                Stack(Text(L("Charts20"),14,Muted),Live(()=>vm.Size(vm.Amount[1].Total),21,Tone(1),true))),
            Live(()=>vm.Total.Total==0?L(vm.Loading?"WaitingForData":"Charts45"):L("Coverage",Pct(Stats.Share(vm.Amount[0].Total+vm.Amount[1].Total,vm.Total.Total))),14,Muted),
            Divider(),Split(Metric(L("Charts50"),()=>vm.S.Totals.Past.LastOrDefault(x=>x.Key==DateTime.Today.AddDays(-1)).Value.Index),
                Metric(L("Charts51"),()=>PriorMonth())),
            Split(Metric(L("Charts52"),()=>Daily().Min()),Metric(L("Charts53"),()=>Daily().Max())));
        summary.VerticalAlignment=VerticalAlignment.Center;
        var trend=new Grid();
        string[] units=["Часы","Дни","Недели","Месяцы","Годы"];
        var trendTitle=Text("",17,Ink,true);
        var back=Btn("‹ Назад",()=>{
            if(indexTrail.TryPop(out var previous))
            {
                (vm.Period,vm.From,vm.To,indexUnit)=previous;
                Go(6);
            }
        });
        back.Visibility=indexTrail.Count==0?Visibility.Collapsed:Visibility.Visible;
        var tools=Line(back,trendTitle,Pick(["Авто",..units],indexUnit+1,i=>{indexUnit=i-1;Go(6);}));
        long version=-1,minute=-1;
        void Refresh()
        {
            if(!vm.Loading && version>=0 && (version==vm.Version || minute==vm.S.Time/60))return;
            version=vm.Loading || vm.Web.Length==0?-1:vm.Version;
            minute=vm.S.Time/60;
            trend.Children.Clear();
            if(vm.Loading || vm.Web.Length==0)
            {
                trend.Children.Add(Text(L(vm.Loading?"WaitingForData":"Charts45"),15,Muted));return;
            }
            var first=Local(Math.Max(vm.Begin,vm.Web.Min(x=>x.K.T))).Date;
            var last=Local(Math.Min(vm.Until-1,vm.S.Time)).Date;
            int unit=indexUnit<0?CalendarStats.Scale(first,last.AddDays(1)):indexUnit;
            var data=vm.Web.GroupBy(x=>CalendarStats.Floor(x.At,unit))
                .ToDictionary(g=>g.Key,g=>g.Index()??double.NaN);
            var dates=new List<DateTime>();
            for(var d=CalendarStats.Floor(first,unit);d<=last;d=CalendarStats.Next(d,unit))dates.Add(d);
            string format=unit switch{0=>"dd.MM HH:mm",1=>"ddd dd.MM",2=>"dd.MM.yy",3=>"MMM yyyy",_=>"yyyy"};
            trendTitle.Text="Индекс · "+units[unit]+" · %";
            var graph=Plot([L("Charts54")],[dates.Select(d=>data.GetValueOrDefault(d,double.NaN)).ToArray()],
                double.NaN,dates.Select(d=>d.ToString(format)).ToArray());
            if(unit>0)
            {
                graph.Cursor=System.Windows.Input.Cursors.Hand;
                graph.SelectPoint=i=>{
                    indexTrail.Push((vm.Period,vm.From,vm.To,indexUnit));
                    var start=dates[i];
                    vm.From=start<first?first:start;
                    var stop=CalendarStats.Next(start,unit).AddDays(-1);
                    vm.To=stop>last?last:stop;
                    vm.Period=8;indexUnit=unit-1;Go(6);
                };
            }
            trend.Children.Add(graph);
        }
        Refresh();updates.Add(Refresh);
        Add(Pane(Pair(gauge,summary,.85,805),true));
        Fill(Pane(Bottom(tools,trend)),260,650);
        Add(Pair(Leaders(2),Leaders(1)));
    }
}

