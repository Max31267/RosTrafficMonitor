namespace RTN;
partial class Shell
{
    readonly string[] colors = ["#5AE0B6", "#FFAA63", "#A2B0C7", "#70BFFF"];
    static ImageSource Brand()
    {
        var group = new DrawingGroup();
        using (var dc = group.Open())
        {
            var pen = new Pen(B("#52E3BD"),12);
            var dark = B("#101D32");
            dc.DrawRoundedRectangle(dark,null,new Rect(0,0,256,256),60,60);
            dc.DrawEllipse(null,pen,new Point(128,128),89,89);
            dc.DrawEllipse(null,new Pen(pen.Brush,7),new Point(128,128),42,89);
            var wave = Geometry.Parse("M22 135 H83 L110 94 139 163 165 123 H231");
            dc.DrawGeometry(null,new Pen(dark,28),wave);
            dc.DrawGeometry(null,new Pen(Brushes.White,12),wave);
            dc.DrawEllipse(Brushes.White,null,new Point(231,123),10,10);
        }
        group.Freeze();
        return new DrawingImage(group);
    }

    static Brush B(string hex)
    {
        var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        b.Freeze();
        return b;
    }

    Brush Surface => B(o.Light ? "#EDF2F5" : "#28313B");
    Brush Rule => B(o.Light ? "#D8E1E5" : "#303A44");
    Brush Rail => B(o.Light ? "#E9EFF2" : "#0E1318");
    Brush Tone(int i) => B(o.Light ? new[]{"#007651","#A54C08","#58667A","#006D98"}[i] : colors[i]);

    Brush Ink => B(o.Light ? "#182325" : "#F3F5F6");

    Brush Muted => B(o.Light ? "#506064" : "#A6B6C2");

    Brush PanelBrush => B(o.Light ? "#FFFFFF" : "#1D242C");

    Brush Accent => B(o.Highlight.Length==7?o.Highlight:o.Light ? "#007665" : "#63E4BC");

    static Thickness M(double n) => new(n);
    static StackPanel Stack(params UIElement[] elements)
    {
        var s = new StackPanel();
        foreach (var e in elements)
            s.Children.Add(e);
        return s;
    }

    static WrapPanel Line(params UIElement[] elements)
    {
        var s = new WrapPanel();
        foreach (var e in elements)
            s.Children.Add(e);
        return s;
    }

    static Grid Split(UIElement a, UIElement b, double ratio = 1)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new() { Width = new(ratio, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        Grid.SetColumn(b, 1);
        g.Children.Add(a);
        g.Children.Add(b);
        return g;
    }

    TextBlock Text(string text, double size = 14, Brush? color = null, bool bold = false) => new()
    {
        Text = text,
        FontSize = size,
        TextWrapping = TextWrapping.Wrap,
        Foreground = color ?? Ink,
        Margin = new(5, 4, 5, 4),
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
        VerticalAlignment = VerticalAlignment.Center
    };
    TextBlock Live(Func<string> get, double size = 14, Brush? color = null, bool bold = false)
    {
        var t = Text(get(), size, color, bold);
        updates.Add(() =>
        {
            var v = get();
            if (v != t.Text)
                t.Text = v;
        });
        return t;
    }

    Border Card(params UIElement[] items) => Pane(Stack(items));
    Button Btn(string name, Action action, bool primary = false)
    {
        var b = new Button
        {
            Style=(Style)FindResource("RtnButton"),
            Content = name,
            FontSize=14,
            FontWeight=FontWeights.SemiBold,
            Margin = M(4),
            Padding = new(14, 8, 14, 8),
            Background = primary ? Accent : Surface,
            Foreground = primary ? B(o.Light ? "#FFFFFF" : "#081626") : Ink,
            BorderBrush = primary ? Accent : Rule,
            BorderThickness = M(1),
            Cursor = Cursors.Hand
        };
        b.Click += (_, _) => Safe(action);
        return b;
    }

    ComboBox Pick(string[] names, int i, Action<int> change)
    {
        var c = new ComboBox
        {
            ItemsSource = names,
            SelectedIndex = i,
            Margin = M(4),
            MinWidth = 106,
            VerticalAlignment = VerticalAlignment.Center
        };
        c.SelectionChanged += (_, _) => Safe(() => change(c.SelectedIndex));
        return c;
    }

    ProgressBar Bar(Func<double> value, string color)
    {
        var b = new ProgressBar
        {
            Style=(Style)FindResource("RtnProgress"),
            Minimum = 0,
            Maximum = 100,
            Height = 6,
            Foreground = B(color),
            Margin = M(5)
        };
        void Set()
        {
            b.Value = Math.Clamp(value(), 0, 100);
        }

        Set();
        updates.Add(Set);
        return b;
    }

    TextBlock Glyph(int code,Brush color)
    {
        var t=Text(char.ConvertFromUtf32(code),16,color);
        t.FontFamily=new("Segoe Fluent Icons, Segoe MDL2 Assets");
        t.Width=21;
        return t;
    }

    static DockPanel Row(UIElement start,UIElement rest)
    {
        var dock=new DockPanel();
        DockPanel.SetDock(start,Dock.Left);
        dock.Children.Add(start);dock.Children.Add(rest);
        return dock;
    }

    static DockPanel Ends(UIElement start,UIElement end)
    {
        var dock=new DockPanel();
        DockPanel.SetDock(end,Dock.Right);
        dock.Children.Add(end);dock.Children.Add(start);
        return dock;
    }

    Border Divider()=>new(){Height=1,Background=Rule,Margin=new(4,10,4,10)};

    Grid WithEmptyState(DataGrid grid)
    {
        var host=new Grid();
        host.Children.Add(grid);
        var note=Text(o.Level==3?Lexicon.Pick(Lexicon.Lines("empty"),page.ToString()):L("Charts28"),16,Muted);
        note.HorizontalAlignment=HorizontalAlignment.Center;
        note.IsHitTestVisible=false;
        void Sync()=>note.Visibility=grid.Items.Count==0?Visibility.Visible:Visibility.Collapsed;
        Sync();updates.Add(Sync);
        grid.ItemContainerGenerator.ItemsChanged+=(_,_)=>Sync();
        host.Children.Add(note);
        return host;
    }

    void StyleTable(DataGrid grid)
    {
        grid.Margin=M(6);
        grid.RowHeight=double.NaN;grid.MinRowHeight=o.Compact?32:47;grid.HorizontalScrollBarVisibility=ScrollBarVisibility.Auto;grid.ColumnWidth=new DataGridLength(1,DataGridLengthUnitType.Star);
        grid.RowBackground=PanelBrush;
        grid.SetResourceReference(Control.BorderBrushProperty,"RtnRule");
        grid.Resources["SystemAccentColorBrush"]=Accent;
        grid.Resources["SystemAccentColorPrimaryBrush"]=Accent;
        grid.Resources["AccentFillColorDefaultBrush"]=Accent;
        grid.AlternatingRowBackground=B(o.Light?"#F6F9F9":"#202932");
        grid.GridLinesVisibility=DataGridGridLinesVisibility.Horizontal;
        grid.HorizontalGridLinesBrush=Rule;
        grid.ColumnHeaderHeight=o.Compact?34:43;
        grid.EnableRowVirtualization=true;
        grid.CanUserReorderColumns=true;
        grid.CanUserSortColumns=true;
        grid.FontSize=o.Compact?13:14;
        grid.BorderThickness=M(1);
        grid.BorderBrush=Rule;
        grid.CanUserResizeRows=false;
    }


    Brush CanvasBrush=>B(o.Light?"#F2F5F7":"#13181E");
    Brush OnAccent=>B(o.Light?"#FFFFFF":"#0C2924");
    Brush SelectedBrush=>B(o.Light?"#D6EFE8":"#1A3834");
    Border Pane(UIElement content, bool highlight=false) => new()
    {
        Child=content, Padding=M(16), CornerRadius=new(13), Margin=M(6),
        Background=highlight?new LinearGradientBrush(o.Light?Color.FromRgb(218,244,238):Color.FromRgb(23,58,56),
            ((SolidColorBrush)PanelBrush).Color,15):PanelBrush,
        BorderBrush=highlight?B(o.Light?"#AAD7CC":"#31544E"):Rule, BorderThickness=M(1)
    };

    static Reflow Tiles(double min,int max,params UIElement[] tiles)=>new(min,max,tiles);
    static Reflow Pair(UIElement a,UIElement b,double ratio=1,double breakpoint=820)
        =>new(0,2,[a,b],breakpoint,ratio,1);
    TextBlock Caption(string label)=>Text(label.ToUpper(CultureInfo.CurrentUICulture),11,Muted,true);
    Border Emblem(int code,Brush color,double side=38)
    {
        var glyph=Glyph(code,color);
        glyph.Margin=M(0);
        glyph.FontSize=side*.49;
        glyph.Width=side;
        glyph.TextAlignment=TextAlignment.Center;
        var shade=color.Clone();
        shade.Opacity=.12;
        return new(){Width=side,Height=side,CornerRadius=new(side*.29),Child=glyph,Background=shade,Margin=M(4)};
    }

    Border Metric(string label,int icon,Func<string> value,Brush color)
    {
        var number=Live(value,23,Ink,true);
        var fit=new Viewbox {Child=number,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Left,Height=41};
        return Pane(Stack(Ends(Text(label,14,Muted,true),Glyph(icon,color)),fit));
    }
    void Fill(FrameworkElement child,double min=220,double max=double.PositiveInfinity)
    {
        body.Fill=child; body.Minimum=min;body.Maximum=max;
        Add(child);
    }
    static Grid Bottom(UIElement top,UIElement content,UIElement? foot=null)
    {
        var grid=new Grid();
        grid.RowDefinitions.Add(new(){Height=GridLength.Auto});
        grid.RowDefinitions.Add(new());
        grid.Children.Add(top);
        Grid.SetRow(content,1);grid.Children.Add(content);
        if(foot!=null)
        {
            grid.RowDefinitions.Add(new(){Height=GridLength.Auto});
            Grid.SetRow(foot,2);grid.Children.Add(foot);
        }
        return grid;
    }
}
