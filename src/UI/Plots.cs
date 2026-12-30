namespace RTN;

// Retained WPF drawings. A static plot schedules no animation or render timer.
sealed class TrafficPlot : FrameworkElement
{
    readonly string[] names;
    readonly string[]? labels;
    readonly Pen[] pens;
    readonly Pen grid;
    readonly Brush ink;
    readonly Typeface font = new("Segoe UI");
    double[][] data;
    double left;
    int hover = -1;

    public TrafficPlot(string[] names, double[][] data, string[]? labels, Brush[] colors, Brush ink, Brush line)
    {
        this.names = names;
        this.labels = labels;
        this.data = data;
        this.ink = ink;
        pens = colors.Select(color => new Pen(color, 2) { LineJoin = PenLineJoin.Round }).ToArray();
        grid = new Pen(line, 1);
        foreach (var pen in pens) pen.Freeze();
        grid.Freeze();
        ClipToBounds = true;
        ToolTipService.SetInitialShowDelay(this, 80);
    }

    public void Set(double[][] values)
    {
        if (data.Length == values.Length && data.Zip(values).All(p => p.First.AsSpan().SequenceEqual(p.Second))) return;
        data = values;
        hover = -1;
        InvalidateVisual();
    }

    public Action<int>? SelectPoint {get;set;}
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        int n=data[0].Length;
        if(SelectPoint==null || n==0 || ActualWidth<=left+8)return;
        int i=Math.Clamp((int)Math.Round((e.GetPosition(this).X-left)*(n-1)/(ActualWidth-left-8)),0,n-1);
        if(double.IsFinite(data[0][i]))SelectPoint(i);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int n = data[0].Length;
        if (n == 0 || ActualWidth <= left + 8) return;
        int i = Math.Clamp((int)Math.Round((e.GetPosition(this).X - left) * (n - 1) / (ActualWidth - left - 8)), 0, n - 1);
        if (hover == i) return;
        hover = i;
        ToolTip = (labels == null ? "" : labels[i] + "\n") + string.Join("\n", names.Select((name, j) => name + "   " + (double.IsFinite(data[j][i])?data[j][i].ToString("N3"):"Нет наблюдений")));
    }

    protected override void OnRender(DrawingContext dc)
    {
        var size = RenderSize;
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(size));
        if (size.Width < 60 || size.Height < 32 || data[0].Length == 0) return;
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        FormattedText Label(string text) => new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, font, 11, ink, dpi);
        double max = Math.Max(.001, data.Max(v => v.Where(double.IsFinite).DefaultIfEmpty().Max()));
        double magnitude = Math.Pow(10, Math.Floor(Math.Log10(max)));
        max = Math.Ceiling(max / magnitude * 2) * magnitude / 2;
        string Format(double value) => value.ToString(max >= 100 ? "N0" : max >= 1 ? "0.##" : "0.####");
        double height = size.Height - (labels == null ? 20 : 38);
        int steps = height < 100 ? 2 : 4;
        var ticks = Enumerable.Range(0, steps + 1).Select(i => Label(Format(max * i / steps))).ToArray();
        left = ticks.Max(t => t.WidthIncludingTrailingWhitespace) + 12;
        double width = size.Width - left - 8;
        if (width < 8 || height < 8) return;
        double X(int i, int n) => left + (n == 1 ? width / 2 : width * i / (n - 1));
        double Y(double v) => 10 + height * (1 - v / max);
        for (int i = 0; i <= steps; i++)
        {
            double v = max * i / steps, y = Y(v);
            var text = ticks[i];
            dc.DrawText(text, new(left - text.Width - 8, y - text.Height / 2));
            dc.DrawLine(grid, new(left, y), new(left + width, y));
        }
        if (labels is { Length: > 0 })
        {
            int step = Math.Max(1, (int)Math.Ceiling(labels.Length * 56 / width));
            for (int i = 0; i < labels.Length; i += step)
            {
                var text = Label(labels[i]);
                dc.DrawText(text, new(Math.Clamp(X(i, labels.Length) - text.Width / 2, 0, Math.Max(0, size.Width - text.Width)), height + 16));
            }
        }
        for (int j = data.Length - 1; j >= 0; j--)
        {
            var v = data[j];
            if(SelectPoint!=null || v.Any(double.IsNaN))
            {
                Point? previous=null;
                for(int i=0;i<v.Length;i++)
                {
                    if(!double.IsFinite(v[i])){previous=null;continue;}
                    var point=new Point(X(i,v.Length),Y(v[i]));
                    if(previous is Point last)dc.DrawLine(pens[j],last,point);
                    if(v.Length<400 || previous==null)dc.DrawEllipse(pens[j].Brush,null,point,3,3);
                    previous=point;
                }
                continue;
            }
            if (v.Length == 1) { dc.DrawEllipse(pens[j].Brush, null, new(X(0, 1), Y(v[0])), 4, 4); continue; }
            if (v.Length == 0 || v.All(x => x == 0)) continue;
            var curve = new StreamGeometry();
            using (var g = curve.Open())
            {
                g.BeginFigure(new(left, Y(v[0])), false, false);
                for (int i = 1; i < v.Length; i++) g.LineTo(new(X(i, v.Length), Y(v[i])), true, false);
            }
            curve.Freeze();
            dc.DrawGeometry(null, pens[j], curve);
        }
    }
}

sealed class TrafficRing(Brush[] colors) : FrameworkElement
{
    readonly long[] values = new long[3];
    public void Set(Row[] rows, Func<long, string> size)
    {
        Span<long> next = stackalloc long[3];
        next.Clear();
        foreach (var row in rows) if (row.Cat < 3) next[row.Cat] += row.V.Total;
        if (next.SequenceEqual(values)) return;
        next.CopyTo(values);
        ToolTip = string.Join("\n", values.Select((x, i) => Dashboard.Neutral[i] + "   " + size(x)));
        InvalidateVisual();
    }
    protected override void OnRender(DrawingContext dc)
    {
        var center = new Point(RenderSize.Width / 2, RenderSize.Height / 2);
        double radius = Math.Min(center.X, center.Y) * .84, angle = -Math.PI / 2;
        if (radius <= 0) return;
        long total = values.Sum();
        Point At(double a) => new(center.X + radius * Math.Cos(a), center.Y + radius * Math.Sin(a));
        for (int i = 0; i < 4; i++)
        {
            long v = i == 3 ? (total == 0 ? 1 : 0) : values[i];
            if (v == 0) continue;
            var pen = new Pen(colors[i], radius * .22);
            if (v >= total) { dc.DrawEllipse(null, pen, center, radius, radius); return; }
            double next = angle + 2 * Math.PI * v / total;
            var arc = new StreamGeometry();
            using (var path = arc.Open())
            {
                path.BeginFigure(At(angle), false, false);
                path.ArcTo(At(next), new Size(radius, radius), 0, next - angle > Math.PI, SweepDirection.Clockwise, true, false);
            }
            arc.Freeze();
            dc.DrawGeometry(null, pen, arc);
            angle = next;
        }
    }
}
