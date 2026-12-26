using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.SkiaSharpView.WPF;
using SkiaSharp;
using System.Collections.ObjectModel;

namespace RTN;
partial class Shell
{
    int interval, dir;
    static SolidColorPaint Paint(string color, float w = 1) => new(SKColor.Parse(color), w);
    Grid Ring(Func<Row[]> get, double height = 224, bool live = true)
    {
        var g = new Grid
        {
            Height = height
        };
        var values = Enumerable.Range(0, 4).Select(_ => new ObservableCollection<double> { 0 }).ToArray();
        var pie = new PieChart
        {
            Background = PanelBrush,
            Series = values.Select((a, i) => new PieSeries<double> { Values = a, Name = i < 3 ? Neutral[i] : "—", InnerRadius = height * .34, Fill = Paint(i < 3 ? colors[i] : "#36455A"), Stroke = null, Pushout = 0 }).ToArray()
        };
        var label = Text("", height / 11, Ink, true);
        label.HorizontalAlignment = HorizontalAlignment.Center;
        void Tick()
        {
            var rows = get();
            long total = rows.SumV().Total;
            for (int i = 0; i < 4; i++)
            {
                double x = i == 3 ? (total == 0 ? 1 : 0) : rows.Where(r => r.Cat == i).SumV().Total;
                if (values[i][0] != x)
                    values[i][0] = x;
            }

            label.Text = vm.Size(total);
        }

        Tick();
        if (live)
            updates.Add(Tick);
        g.Children.Add(pie);
        g.Children.Add(label);
        return g;
    }

    CartesianChart Plot(string[] names, double[][] data, double height = 190, string[]? labels = null)
    {
        var axis = new Axis
        {
            LabelsPaint = Paint("#94A3B8"),
            TextSize = 11,
            Labels = labels,
            IsVisible = labels != null
        };
        return new CartesianChart
        {
            Background = PanelBrush,
            Height = height,
            AnimationsSpeed = TimeSpan.FromMilliseconds(280),
            XAxes = [axis],
            YAxes = [new Axis
            {
                MinLimit = 0,
                LabelsPaint = Paint("#94A3B8"),
                TextSize = 11,
                SeparatorsPaint = Paint("#334155")
            }

            ],
            Series = data.Select((v, i) => new LineSeries<double> { Name = names[i], Values = v, Stroke = Paint(colors[i], 2.5f), Fill = new SolidColorPaint(SKColor.Parse(colors[i]).WithAlpha(20)), GeometrySize = 0, LineSmoothness = .28 }).ToArray()
        };
    }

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
        var chart = Plot(Neutral[..2], [[], []]);
        void Refresh()
        {
            var data = new[]
            {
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
                foreach (var row in vm.S.History.Where(r => r.Cat < 2))
                    Put(row.K.T, row.Cat, row.V.Select(dir));
            else
                foreach (var s in vm.S.Seconds)
                    for (int i = 0; i < 2; i++)
                        Put(s.Time, i, s.Values[i].Select(dir));
            int j = 0;
            foreach (var series in chart.Series.Cast<LineSeries<double>>())
                series.Values = data[j++];
        }

        Refresh();
        updates.Add(Refresh);
        return Card(Line(Text(L("Charts13"), 17, Ink, true), Pick([L("Charts14"), L("Charts15"), L("Charts16"), L("Charts17"), L("Charts18")], interval, i =>
        {
            interval = i;
            Go(0);
        }), Pick([L("Atlas2"), L("Atlas3"), L("Atlas4")], dir, i =>
        {
            dir = i;
            Go(0);
        })), Line(Text(L("Charts19"), 13, B(colors[0])), Text(L("Charts20"), 13, B(colors[1])), Live(() => vm.Both(vm.Rate))), chart, Live(() => Local(vm.S.Time - span).ToString("HH:mm:ss") + "    →    " + Local(vm.S.Time).ToString("HH:mm:ss"), 12, Muted));
    }

    void Overview()
    {
        if (!Network.Installed)
            Add(Driver());
        UIElement Category(int i)
        {
            var c = Card(Text(vm.Categories[i], 14, B(colors[i]), true), Live(() => vm.Size(vm.Amount[i].Total) + (i == 3 ? "" : "   ·   " + Pct(Stats.Share(vm.Amount[i].Total, vm.Total.Total))), 19, Ink, true), Live(() => "↓ " + vm.Size(vm.Amount[i].Down) + "   ↑ " + vm.Size(vm.Amount[i].Up), 12, Muted), Live(() => vm.Both(vm.Speed[i]), 12, Muted));
            c.ToolTip = Neutral[i];
            return c;
        }

        Add(Split(Card(Text(L("Charts21"), 17, Ink, true), Ring(() => vm.Web, 300), Live(() => vm.Both(vm.Rate), 15, Accent)), Stack(Category(0), Category(1), Category(2)), .9));
        Add(Split(Money(), Card(Text(L("Charts22"), 16, Ink, true), Live(() => L("Charts23", vm.Used, o.Limit), 23), Bar(() => (double)vm.Percent, colors[1]), Live(() => L("Charts24", vm.Percent, vm.Remaining), 14, Muted), Btn(L("Charts25"), () => Go(5)))));
        Add(SpeedGraph());
        Border Top(bool apps) => Card(Text(apps ? L("Charts26") : L("Charts27"), 17, Ink, true), Live(() =>
        {
            var list = vm.Web.Where(r => apps || r.Cat != 2).GroupBy(r => apps ? r.K.App : r.K.Country).OrderByDescending(g => g.SumV().Total).Take(5).Select(g => (apps ? AppName(g.Key) : Country(g.Key)) + "    ·    " + vm.Size(g.SumV().Total));
            return string.Join("\n\n", list.DefaultIfEmpty(L("Charts28")));
        }));
        Add(Split(Top(false), Top(true)), Category(3));
        for (int i = 0; i < 4; i++)
        {
            int j = i;
            Add(Live(() => vm.Categories[j] + L("Charts29") + vm.SpeedText(vm.Amount[j].Total / Math.Max(1, vm.S.Active(vm.Begin, vm.Until))) + L("Charts30") + vm.SpeedText(vm.S.Peak(vm.Begin, vm.Until, j)), 13, Muted));
        }
    }

    Border Money()
    {
        var value = Text("", 30, Accent, true);
        decimal last = -1;
        void Update()
        {
            if (last == vm.Cost)
                return;
            last = vm.Cost;
            value.Text = $"{last:N4} ₽";
            var t = new TranslateTransform();
            value.RenderTransform = t;
            t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(7, 0, TimeSpan.FromMilliseconds(280)));
        }

        updates.Add(Update);
        Update();
        return Card(Text(Debt, 16, Ink, true), value, Live(() => L("Charts31", (o.Charge(vm.Used + vm.Current * 60) - vm.Cost)), 13), Text(L("Charts32"), 12, Muted));
    }

    void Limits()
    {
        Add(Money(), Card(Live(() => L("Charts33", vm.Start, vm.End.AddDays(-1), vm.Used, o.Limit, vm.Percent), 18), Bar(() => (double)vm.Percent, colors[1]), Live(() => L("Charts34", vm.Remaining, Math.Max(0, vm.Used - o.Limit))), Live(() => string.Join("     ", new[] { L("Charts35"), L("Charts36"), L("Charts37"), L("Charts38") }.Select((name, i) => name + "  " + o.Cost(vm.Foreign, new[] { vm.S.Session, Unix(DateTime.Today), Unix(new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1)), 0 }[i], vm.S.Time + 1).ToString("N4") + " ₽"))), Text(L("Charts39"), 12, Muted)), Card(Text(o.Humor ? L("Charts40") : L("Charts41"), 18, Ink, true), Live(() => L("Charts42") + vm.BudgetEnd(vm.Current)), Live(() => L("Charts43") + vm.BudgetEnd(vm.Average)), Live(() => L("Charts44") + vm.Eta(vm.Remaining, vm.Average)), Live(() => vm.Average < 0 ? L("Charts45") : L("Charts46", vm.Forecast, o.Charge(vm.Forecast), 12 * o.Charge(vm.Average * 2629800))), Live(() =>
        {
            var day = vm.Remaining * 86400 / Math.Max(1, Unix(vm.End) - vm.S.Time);
            return L("Charts47", day, day * 8000 / o.Video / 60, o.Video);
        }), Text(L("Charts48"), 12, Muted)), Tariff());
    }

    void IndexPage()
    {
        var dial = new Canvas
        {
            Width = 280,
            Height = 150,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        for (int j = 0; j <= 100; j++)
        {
            double a = j * Math.PI / 100;
            var mark = new System.Windows.Shapes.Line
            {
                X1 = 140 - 105 * Math.Cos(a),
                X2 = 140 - 125 * Math.Cos(a),
                Y1 = 135 - 105 * Math.Sin(a),
                Y2 = 135 - 125 * Math.Sin(a),
                Stroke = B(colors[j < 45 ? 1 : j < 55 ? 2 : 0]),
                StrokeThickness = 3
            };
            dial.Children.Add(mark);
        }

        var rot = new RotateTransform(0, 140, 135);
        var needle = new System.Windows.Shapes.Line
        {
            X1 = 140,
            Y1 = 135,
            X2 = 44,
            Y2 = 135,
            Stroke = Ink,
            StrokeThickness = 4,
            RenderTransform = rot
        };
        dial.Children.Add(needle);
        void Update()
        {
            var x = vm.Web.Index();
            needle.Visibility = x == null ? Visibility.Hidden : Visibility.Visible;
            rot.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(x.GetValueOrDefault() * 1.8, TimeSpan.FromMilliseconds(400)));
        }

        Update();
        updates.Add(Update);
        var days = vm.Web.GroupBy(r => r.At.Date).OrderBy(g => g.Key).Where(g => g.Index() != null).ToArray();
        var all = vm.S.History.GroupBy(r => r.At.Date).Select(g => g.Index()).ToArray();
        var month = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        Add(Card(dial, Live(() => Pct(vm.Web.Index()) + (o.Humor && vm.Web.Index()is double x ? "    ·    " + Rank(x) : ""), 24, Accent, true), Text(L("Charts49"), 13, Muted), Text(L("Charts50") + Pct(vm.S.History.Where(r => r.At.Date == DateTime.Today.AddDays(-1)).Index()) + L("Charts51") + Pct(vm.S.History.Between(Unix(month.AddMonths(-1)), Unix(month)).Index())), Text(L("Charts52") + Pct(all.Min()) + L("Charts53") + Pct(all.Max()))));
        if (days.Length > 0)
            Add(Card(Plot([L("Charts54")], [days.Select(g => g.Index()!.Value).ToArray()], 230, days.Select(g => g.Key.ToString("dd.MM")).ToArray())));
    }
}
