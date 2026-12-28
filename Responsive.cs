namespace RTN;

// Sizes are logical WPF units. Measure the local container, including when
// the window is snapped, the navigation collapses or the monitor DPI changes.
sealed class Reflow : Grid
{
    readonly double min, breakpoint;
    readonly int maximum;
    readonly double[] weights;
    int count;
    public Reflow(double min, int maximum, UIElement[] items, double breakpoint=0, params double[] weights)
    {
        this.min=min;
        this.maximum=maximum;
        this.breakpoint=breakpoint;
        this.weights=weights;
        foreach(var item in items) Children.Add(item);
    }
    protected override Size MeasureOverride(Size size)
    {
        int wanted=double.IsInfinity(size.Width)?maximum:
            breakpoint>0 ? (size.Width<breakpoint?1:maximum):
            Math.Clamp((int)(size.Width/min),1,maximum);
        wanted=Math.Min(wanted,Math.Max(1,Children.Count));
        if(count!=wanted)
        {
            count=wanted;
            ColumnDefinitions.Clear();
            RowDefinitions.Clear();
            for(int i=0;i<count;i++)
                ColumnDefinitions.Add(new(){Width=new(count==weights.Length?weights[i]:1,GridUnitType.Star)});
            for(int i=0;i<Children.Count;i++)
            {
                if(i%count==0)RowDefinitions.Add(new());
                SetColumn(Children[i],i%count);
                SetRow(Children[i],i/count);
            }
        }
        return base.MeasureOverride(size);
    }
}

// One flexible child occupies free height. It is measured with a finite
// viewport so that data grids continue virtualizing rows inside a page.
sealed class PageBody : Panel
{
    public FrameworkElement? Fill;
    public Func<double,double>? MinimumForWidth;
    public double Minimum=200, Maximum=double.PositiveInfinity;
    double viewport, fillHeight;
    public void SetViewport(double height)
    {
        if(Math.Abs(viewport-height)<.5)return;
        viewport=height;
        InvalidateMeasure();
    }
    protected override Size MeasureOverride(Size size)
    {
        double fixedHeight=0, width=0;
        foreach(UIElement c in Children)
        {
            if(c==Fill)continue;
            c.Measure(new(size.Width,double.PositiveInfinity));
            fixedHeight+=c.DesiredSize.Height;
            width=Math.Max(width,c.DesiredSize.Width);
        }
        fillHeight=0;
        if(Fill!=null)
        {
            fillHeight=Math.Clamp(viewport-fixedHeight,MinimumForWidth?.Invoke(size.Width)??Minimum,Maximum);
            Fill.Measure(new(size.Width,fillHeight));
            fillHeight=Math.Max(fillHeight,Fill.DesiredSize.Height);
            width=Math.Max(width,Fill.DesiredSize.Width);
        }
        return new(Math.Min(width,size.Width),fixedHeight+fillHeight);
    }
    protected override Size ArrangeOverride(Size size)
    {
        double y=0;
        foreach(UIElement c in Children)
        {
            double h=c==Fill?fillHeight:c.DesiredSize.Height;
            c.Arrange(new Rect(0,y,size.Width,h));
            y+=h;
        }
        return size;
    }
}

sealed class PageState
{
    public string Search="";
    public double Scroll;
    public string? Selection;
    public double ListScroll;
    public readonly List<Action> Updates=[];
    public readonly List<Action> Cleanup=[];
    public void Release()
    {
        foreach(var action in Cleanup) action();
        Cleanup.Clear();
        Updates.Clear();
    }
}
