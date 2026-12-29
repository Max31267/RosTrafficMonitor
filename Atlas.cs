using Shape = System.Windows.Shapes.Path;

namespace RTN;
partial class Shell
{
    int direction;
    static readonly Lazy<List<(string code, Geometry geo, Point center, int rank)>> atlas = new(() =>
    {
        var result = new List<(string, Geometry, Point, int)>();
        using var doc = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "world.json")));
        foreach (var f in doc.RootElement.GetProperty("features").EnumerateArray())
        {
            var props = f.GetProperty("properties");
            string code = props.GetProperty("ISO_A2").GetString()!;
            if (code == "-99")
                code = props.GetProperty("ADM0_A3").GetString() switch
                {
                    "FRA" => "FR",
                    "NOR" => "NO",
                    "KOS" => "XK",
                    _ => "??"
                };
            var geom = f.GetProperty("geometry");
            var coords = geom.GetProperty("coordinates");
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                void Polygon(JsonElement p)
                {
                    foreach (var ring in p.EnumerateArray())
                    {
                        var points = ring.EnumerateArray().Select(c => new Point((c[0].GetDouble() + 180) * 3, (90 - c[1].GetDouble()) * 3)).ToArray();
                        ctx.BeginFigure(points[0], true, true);
                        ctx.PolyLineTo(points[1..], true, false);
                    }
                }

                if (geom.GetProperty("type").GetString() == "Polygon")
                    Polygon(coords);
                else
                    foreach (var poly in coords.EnumerateArray())
                        Polygon(poly);
            }

            g.Freeze();
            result.Add((code, g, new((props.GetProperty("LABEL_X").GetDouble() + 180) * 3, (90 - props.GetProperty("LABEL_Y").GetDouble()) * 3), props.GetProperty("LABELRANK").GetInt32()));
        }

        return result.OrderByDescending(item => item.Item2.GetArea()).ToList();
    });
    internal static double MapOffset(double offset, double cursor, double ratio, double extent, double viewport)
    {
        double limit = Math.Max(0, (extent - viewport) / 2);
        return Math.Clamp(cursor + (offset - cursor) * ratio, -limit, limit);
    }

    void Map()
    {
        var world = new Canvas
        {
            Width = 1080,
            Height = 540,
            Background = Brushes.Transparent
        };
        var zoom = new ScaleTransform();
        var pan = new TranslateTransform(o.MapX,o.MapY);
        zoom.ScaleX=zoom.ScaleY=Math.Clamp(o.MapZoom,1,12);
        CurrentPage.Cleanup.Add(()=>{o.MapZoom=zoom.ScaleX;o.MapX=pan.X;o.MapY=pan.Y;o.Save();});
        var view = new Viewbox
        {
            Child = world,
            RenderTransform = new TransformGroup
            {
                Children =
                {
                    zoom,
                    pan
                }
            },
            RenderTransformOrigin = new(.5, .5)
        };
        var host = new Grid
        {
            MinHeight=220,
            ClipToBounds = true,
            Background = new RadialGradientBrush(Color.FromRgb(16, 43, 65), Color.FromRgb(7, 17, 34))
        };
        host.Children.Add(view);
        string? selection = null;
        string? pinned = null;
        var country=Text("",19,Ink,true);
        var amount=Text("",24,Accent,true);
        var compare=Text("",13,Muted);
        Border detail=null!;
        detail=Card(Ends(country,Btn("×",()=>Overlay(null))),amount,compare,
            Btn(L("OpenCountry"),()=>{if(pinned!=null){query=pinned;Go(2);}},true));
        detail.MaxWidth=300;
        detail.HorizontalAlignment=HorizontalAlignment.Right;
        detail.VerticalAlignment=VerticalAlignment.Top;
        detail.Visibility=Visibility.Collapsed;
        void Overlay(string? code)
        {
            pinned=code;
            detail.Visibility=code==null?Visibility.Collapsed:Visibility.Visible;
            if(code==null)return;
            var v=vm.Web.Where(r=>r.K.Country==code).SumV();
            country.Text=Country(code);
            amount.Text=vm.Size(v.Select(direction));
            compare.Text="↓ "+vm.Size(v.Down)+"      ↑ "+vm.Size(v.Up);
        }
        Point start = default;
        double x = 0, y = 0;
        var arcs = new Canvas { IsHitTestVisible = false };
        var labels = new Canvas { IsHitTestVisible = false };
        host.Children.Add(labels);
        var captions = new List<(Shape land, Point center, int rank, Border badge)>();
        var gridLines = new GeometryGroup();
        for (int i = 90; i < 1080; i += 90)
            gridLines.Children.Add(new LineGeometry(new(i, 0), new(i, 540)));
        for (int i = 90; i < 540; i += 90)
            gridLines.Children.Add(new LineGeometry(new(0, i), new(1080, i)));
        gridLines.Freeze();
        var mesh = new Shape { Data = gridLines, Stroke = B("#25465D"), Opacity = .38, IsHitTestVisible = false };
        world.Children.Add(mesh);
        double scale = 1;
        void DrawLabels()
        {
            var occupied = new List<Rect>();
            foreach (var (land, center, rank, badge) in captions)
            {
                badge.Visibility = Visibility.Hidden;
                if (!land.IsHitTestVisible || zoom.ScaleX < Math.Pow(1.5, rank - 2)) continue;
                var point = world.TranslatePoint(center, host);
                var size = badge.DesiredSize;
                var rect = new Rect(point.X - size.Width / 2, point.Y - size.Height / 2, size.Width, size.Height);
                if (rect.Left < 0 || rect.Top < 0 || rect.Right > host.ActualWidth || rect.Bottom > host.ActualHeight
                    || occupied.Any(r => r.IntersectsWith(rect))) continue;
                Canvas.SetLeft(badge, rect.X);
                Canvas.SetTop(badge, rect.Y);
                badge.Visibility = Visibility.Visible;
                rect.Inflate(8, 5);
                occupied.Add(rect);
            }
        }
        void Position(double factor = 1, Vector cursor = default)
        {
            double w = host.ActualWidth, h = host.ActualHeight;
            if (w <= 0 || h <= 0) return;
            double level = Math.Clamp(zoom.ScaleX * factor, 1, 12);
            double ratio = level / zoom.ScaleX;
            // Clamp against the fitted map, excluding letterbox margins on either axis.
            double fit = Math.Min(w / 1080, h / 540);
            scale = fit * level;
            pan.X = MapOffset(pan.X, cursor.X, ratio, 1080 * scale, 1080 * fit);
            pan.Y = MapOffset(pan.Y, cursor.Y, ratio, 540 * scale, 540 * fit);
            zoom.ScaleX = zoom.ScaleY = level;
            mesh.StrokeThickness = .75 / scale;
            foreach (var item in captions) item.land.StrokeThickness = .75 / scale;
            foreach (Shape line in arcs.Children) line.StrokeThickness = (double)line.Tag / scale;
            DrawLabels();
        }
        host.SizeChanged += (_, _) => Position();
        host.Loaded += (_, _) => Position();
        host.MouseWheel += (_, e) =>
        {
            if (!host.IsMouseCaptured)
                Position(Math.Pow(1.2, e.Delta / 120d), e.GetPosition(host) - new Point(host.ActualWidth / 2, host.ActualHeight / 2));
            e.Handled = true;
        };
        host.MouseLeftButtonDown += (_, e) =>
        {
            selection = (e.OriginalSource as Shape)?.Tag as string;
            start = e.GetPosition(host);
            x = pan.X;
            y = pan.Y;
            host.CaptureMouse();
        };
        host.MouseMove += (_, e) =>
        {
            if (host.IsMouseCaptured)
            {
                var d = e.GetPosition(host) - start;
                pan.X = x + d.X;
                pan.Y = y + d.Y;
                Position();
            }
        };
        host.MouseLeftButtonUp += (_, e) => {
            host.ReleaseMouseCapture();
            if(selection != null && (e.GetPosition(host)-start).Length<4){
                Overlay(selection);
            }
        };
        var areas = new List<(string code, Shape path, Point center)>();
        foreach (var(code, g, center, rank) in atlas.Value)
        {
            var path = new Shape
            {
                Tag=code,Data = g,
                Stroke = B("#0C182D"),
                StrokeThickness = .6,
                Cursor = Cursors.Hand
            };
            path.MouseLeftButtonDown += (_, e) =>
            {
                if (e.ClickCount == 2)
                {
                    query = code;
                    Go(2);
                    e.Handled = true;
                }
            };
            var badge = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(179, 9, 25, 43)),
                CornerRadius = new(4), Padding = new(5, 1, 5, 2),
                Child = Text(code switch { "US" => "США", "ZA" => "ЮАР", "AE" => "ОАЭ", "CD" => "ДР Конго", _ => Country(code) }, 12, Brushes.White, true),
                Visibility = Visibility.Hidden
            };
            badge.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            labels.Children.Add(badge);
            captions.Add((path, center, code == "??" ? 99 : g.Bounds.Height >= 85 ? 2 : Math.Clamp(rank, g.Bounds.Height < 45 ? 4 : 2, 7), badge));
            path.MouseEnter += (_, _) => path.Stroke = Brushes.White;
            path.MouseLeave += (_, _) => path.Stroke = B("#0C182D");
            areas.Add((code, path, center));
            world.Children.Add(path);
        }


        world.Children.Add(arcs);
        var title = Text("", 15, Accent, true);
        var lookup=new TextBox{Width=170,Margin=M(5),ToolTip="Страна или код"};
        int mode=0;
        lookup.TextChanged+=(_,_)=>Refresh();
        lookup.KeyDown+=(_,e)=>{
            if(e.Key!=System.Windows.Input.Key.Enter)return;
            var hit=areas.FirstOrDefault(x=>x.path.IsHitTestVisible);
            if(hit.code!=null)Overlay(hit.code);
        };
        var selector=Pick(["Все страны","С трафиком","Активны сейчас","За рубежом"],0,i=>{mode=i;Refresh();});
        void Refresh()
        {
            Overlay(pinned);
            bool changed = false;
            var data = vm.Web.Where(r => r.Cat < 2).GroupBy(r => r.K.Country).ToDictionary(g => g.Key, g => g.SumV().Select(direction));
            var live = vm.S.Live.GroupBy(r => r.K.Country).ToDictionary(g => g.Key, g => g.SumV().Select(direction));
            double max = Math.Log(1 + data.Values.DefaultIfEmpty().Max());
            title.Text = L("Atlas1") + data.Count(x => x.Value > 0);
            arcs.Children.Clear();
            foreach (var(code, path, center)in areas)
            {
                long v = data.GetValueOrDefault(code);
                bool hit=(Country(code)+" "+code).Contains(lookup.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)
                    && (mode switch{1=>v>0,2=>live.GetValueOrDefault(code)>0,3=>code!="RU" && v>0,_=>true});
                changed |= path.IsHitTestVisible != hit;
                path.Opacity=hit?1:.13;
                path.IsHitTestVisible=hit;
                if(!hit)continue;
                double intensity = max == 0 ? 0 : Math.Log(v + 1) / max;
                path.Fill = new SolidColorBrush(Color.FromRgb((byte)(30 + intensity * 22), (byte)(52 + intensity * 168), (byte)(80 + intensity * 103)));
                path.ToolTip = Country(code) + "   ·   " + vm.Size(v);
                if (!o.Arcs || live.GetValueOrDefault(code) <= 0)
                    continue;
                Point origin = new((o.Lon + 180) * 3, (90 - o.Lat) * 3);
                var curve = new PathFigure
                {
                    StartPoint = origin,
                    IsClosed = false,
                    IsFilled = false
                };
                curve.Segments.Add(new QuadraticBezierSegment(new((origin.X + center.X) / 2, Math.Min(origin.Y, center.Y) - 55), center, true));
                double size = Math.Clamp(Math.Log10(1 + live[code]) / 7, 0, 1);
                var arc = new Shape
                {
                    Data = new PathGeometry([curve]),
                    Stroke = B("#FBB879"),
                    Tag = .7 + size * 2, StrokeThickness = (.7 + size * 2) / scale,
                    StrokeDashArray = [4, 3],
                    Opacity = .35 + .65 * size,
                    Effect = new System.Windows.Media.Effects.DropShadowEffect
                    {
                        ShadowDepth = 0,
                        Color = Colors.Orange,
                        BlurRadius = 4
                    }
                };
                arc.BeginAnimation(System.Windows.Shapes.Shape.StrokeDashOffsetProperty, new DoubleAnimation(direction == 1 ? 0 : 7, direction == 1 ? 7 : 0, TimeSpan.FromSeconds(.95)));
                arcs.Children.Add(arc);
            }
            if (changed && host.IsLoaded) DrawLabels();
        }

        Refresh();
        updates.Add(Refresh);
        Add(Line(Text("Поиск"),lookup,selector,Pick([L("Atlas2"), L("Atlas3"), L("Atlas4")], direction, i =>
        {
            direction = i;
            Refresh();
        }), title, Flag(L("Atlas5"), o.Arcs, v => o.Arcs = v), Btn(L("Atlas6"), () => {Position(1 / zoom.ScaleX);Overlay(null);})));
        var map=new Grid();
        map.Children.Add(host);
        map.Children.Add(detail);
        Fill(new Border{Child=map,Margin=M(5),BorderBrush=Rule,BorderThickness=M(1)},296);
        Add(
            Line(Text(L("Atlas7"),13,Muted),new Border{Width=180,Height=9,Margin=M(8),
                Background=new LinearGradientBrush(Color.FromRgb(30,52,80),Color.FromRgb(52,220,183),0)},Text(L("Atlas8"),13,Accent),Text(L("Atlas9"),13,Muted)), new Expander{Header=L("MapOptions"),Margin=M(5),Content=Stack(Text(L("Atlas10"),13,Muted),
                Line(Field(L("Atlas11"),o.Lat,s=>o.Lat=(double)Number(s,-90,90)),Field(L("Atlas12"),o.Lon,s=>o.Lon=(double)Number(s,-180,180))),Text("Natural Earth • 1:50m",11,Muted))});
    }
}

