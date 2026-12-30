using System.Windows.Data;
using System.Windows.Media.Imaging;
using System.ComponentModel;

namespace RTN;
partial class Shell
{
    string query = "";
    sealed record Entry(int Rank, string Key, string Name, ImageSource? Icon, long Down, long Up, long Total, long Ru, long Foreign, long Unknown, double Share,double? Peak,double? Average, double Speed, decimal Cost, string Status,int? Score,string Explanation, string Partners,string Group);
    readonly Dictionary<string, ImageSource?> icons = new();
    ImageSource? Picture(string key, bool app)
    {
        if (icons.TryGetValue(key, out var icon))
            return icon;
        try
        {
            if (app && key.Length>0)
            {
                var matches=Process.GetProcessesByName(Path.GetFileNameWithoutExtension(key));
                using var proc = matches.FirstOrDefault();
                foreach(var other in matches.Skip(1))other.Dispose();
                if (proc?.MainModule?.FileName is string path)
                {
                    using var ico = System.Drawing.Icon.ExtractAssociatedIcon(path);
                    if (ico != null)
                        icon = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                }
            }
            else if (key.Length == 2 && key.All(char.IsAsciiLetter))
                icon = new BitmapImage(new Uri(Path.Combine(AppContext.BaseDirectory, "flags", key.ToLowerInvariant() + ".png")));
        }
        catch
        {
        }

        if(icon==null && app)
        {
            var mark=new DrawingGroup();
            using(var dc=mark.Open())
            {
                dc.DrawRoundedRectangle(SelectedBrush,null,new Rect(0,0,22,22),5,5);
                var pen=new Pen(Accent,1.4);
                dc.DrawRoundedRectangle(null,pen,new Rect(5,5.5,12,11),1,1);
                dc.DrawLine(pen,new Point(5,9),new Point(17,9));
            }
            mark.Freeze();
            icon=new DrawingImage(mark);
        }
        return icons[key] = icon;
    }

    void Table()
    {
        bool apps = page == 1, history = page == 4;
        var tableKey=apps?"apps":history?"history":"countries";
        var filter=PreferencesFor(tableKey);
        var exact=page==2 && query!=""?query:null;
        var search=Search(exact??CurrentPage.Search,L("FindTable"));
        query="";
        search.TextChanged+=(_,_)=>exact=null;
        var leaders = Text("", 16, Accent, true);
        var grid = new DataGrid
        {
            IsReadOnly = true,
            AutoGenerateColumns = false,
            CanUserAddRows = false,
            SelectionMode = DataGridSelectionMode.Single,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            MinHeight = 120,
            Background = PanelBrush,
            Foreground = Ink,
            RowHeight = 38,
            BorderThickness = M(0)
        };
        StyleTable(grid);
        grid.ColumnWidth=new DataGridLength(1,DataGridLengthUnitType.Star);
        void Col(string title,string prop,string? format=null)
        {
            if(prop=="Partners" && o.Flags){grid.Columns.Add(Partners());return;}
            bool bytes=prop is "Total" or "Down" or "Up" or "Unknown" or "Foreign" or "Ru";
            var c=new DataGridTextColumn{Header=title,Binding=new Binding(prop){Converter=bytes?new ByteDisplay(vm):null,
                TargetNullValue="—",StringFormat=bytes?null:format},SortMemberPath=prop,MinWidth=prop switch
                {"Name"=>164,"Average"=>148,"Peak"=>123,"Score"=>84,"Status"=>230,"Rank"=>48,"Key"=>65,"Unknown"=>156,"Partners"=>120,_=>106}};
            if(prop is "Name" or "Status" or "Partners" or "Key") c.ElementStyle=Wrapped(prop);
            else c.ElementStyle=NumberCell(prop,bytes);
            if(prop is "Score" or "Status")
            {
                var cell=new Style(typeof(TextBlock),c.ElementStyle);
                cell.Setters.Add(new Setter(ToolTipProperty,new Binding("Explanation")));
                c.ElementStyle=cell;
            }
            if(prop is "Name" or "Status") c.Width=new DataGridLength(1.7,DataGridLengthUnitType.Star);
            grid.Columns.Add(c);
        }
        if (!history)
        {
            var img = new FrameworkElementFactory(typeof(Image));
            img.SetBinding(Image.SourceProperty, new Binding("Icon"));
            img.SetValue(WidthProperty, 22d);
            img.SetValue(HeightProperty,22d);
            img.SetValue(Image.StretchProperty,Stretch.Uniform);
            img.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);
            img.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);
            grid.Columns.Add(new DataGridTemplateColumn { MinWidth=44, Width=new DataGridLength(44), CanUserResize=false, CellTemplate = new DataTemplate { VisualTree = img } });
        }

        if (apps)
            Col("№", "Rank");
        Col(history ? L("Tables298") : apps ? L("Tables299") : L("Tables300"), "Name");
        if (!apps && !history)
            Col(L("Tables301"), "Key");
        Col(L("Tables305"), "Total", "N0");
        if(!history){
            Col("Пик, "+(o.Bits?"Мбит/с":"МБ/с"),"Peak","N3");
            Col("Средняя, "+(o.Bits?"Мбит/с":"МБ/с"),"Average","N3");
        }
        Col(L("Tables306"), "Down", "N0");
        Col(L("Tables307"), "Up", "N0");
        if (apps)
        {
            if(o.Groups.Keys.Any(k=>k.StartsWith("app:")))Col("Группа","Group");
            if(o.Humor && o.Jokes.Apps) Col(L("Tables311"),"Status");
            if(o.Level==3 && o.Jokes.Apps && o.Jokes.Score) Col("Баллы","Score");
            Col(L("Tables302"), "Foreign", "N0");
            Col(L("Tables303"), "Ru", "N0");
            Col(L("Tables304"), "Unknown", "N0");
        }

        if(page==2 && o.Humor && o.Jokes.Countries)Col(L("Tables311"),"Status");
        if (!history)
            Col(o.Bits ? L("Desktop111") : L("Tables308"), "Speed", "N3");
        Col(apps ? L("Tables309") : L("Tables310"), "Share", "N2");
        var bar = new FrameworkElementFactory(typeof(ProgressBar));
        bar.SetValue(StyleProperty,FindResource("RtnProgress"));
        bar.SetBinding(ProgressBar.ValueProperty, new Binding("Share"));
        bar.SetValue(HeightProperty, 6d);
        bar.SetValue(MarginProperty, new Thickness(10,0,15,0));bar.SetValue(Control.ForegroundProperty,Accent);
        grid.Columns.Add(new DataGridTemplateColumn { Header = "", MinWidth=110,CellTemplate = new DataTemplate { VisualTree = bar } });
        if (apps)
        {
            Col("≈ ₽", "Cost", "N2");
            Col(L("Shell272"), "Partners");

        }

        if(apps)grid.Columns[1].Width=new DataGridLength(48);
        var info=Stack();
        var drawer=new ScrollViewer{Content=info,Visibility=Visibility.Collapsed,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var dock=new DockPanel();
        dock.Children.Add(drawer);
        dock.Children.Add(WithEmptyState(grid));
        dock.SizeChanged+=(_,e)=>{
            bool side=e.NewSize.Width>1120;
            DockPanel.SetDock(drawer,side?Dock.Right:Dock.Bottom);
            drawer.Width=side?Math.Clamp(e.NewSize.Width*.29,340,540):double.NaN;
            drawer.Height=side?double.NaN:Math.Clamp(e.NewSize.Height*.42,125,295);
        };
        bool changing = false;
        string KeyOf(Row r) => apps ? r.K.App : history ? r.At.ToString("yyyy-MM-dd HH:00") : r.K.Country;
        var source=new System.Collections.ObjectModel.ObservableCollection<Entry>();
        grid.ItemsSource=source;
        var pageState=CurrentPage;
        var storedKey=pageState.Selection;
        pageState.Cleanup.Add(()=>pageState.Selection=(grid.SelectedItem as Entry)?.Key);
        bool selectFirst=exact!=null;
        long displayed=-1;
        long lastVersion=-1;
        string? lastSearch=null;
        void Refresh(bool force=false)
        {
            if (!force && lastVersion==vm.Version && lastSearch==search.Text && history) return;
            if(vm.Loading)return;
            lastSearch=search.Text;
            lastVersion=vm.Version;
            var selected = (grid.SelectedItem as Entry)?.Key ?? storedKey;
            storedKey=null;

            var speeds = vm.PeriodLive.Web().GroupBy(KeyOf).ToDictionary(g => g.Key, g => g.SumV().Total);
            var cost = apps ? vm.PeriodCost() : 0;
            decimal volume = o.Gb(vm.Amount[1]);
            long seconds=vm.S.Active(vm.Begin,vm.Until);
            var items = vm.Web.GroupBy(KeyOf).Select(g =>
            {
                var v = g.SumV();
                var foreign = g.Where(r => r.Cat == 1).SumV();
                var ru = g.Where(r => r.Cat == 0).SumV().Total;
                double share = Stats.Share(foreign.Total, ru + foreign.Total);
                string status = ru + foreign.Total < 10000000 ? "—" : new[]
                {
                    L("Tables312"),
                    L("Tables313"),
                    L("Tables314"),
                    L("Tables315"),
                    L("Dashboard82"),
                    L("Tables316")
                }[new[] { 10, 30, 50, 75, 95 }.Count(x => share >= x)];
                var dossier=apps && o.Level>=2 && o.Jokes.Apps ? Assessment.Describe(g.Key,v,foreign,ru,
                    g.Where(x=>x.Cat<2).Select(x=>x.K.Country).Distinct().Count(),
                    o.Level==3?g.Where(r=>r.At.Hour<6).SumV().Total:0,
                    vm.Peaks.GetValueOrDefault(g.Key),o,status):new Dossier(status,null,status);
                if(page==2 && o.Level>=2 && o.Jokes.Countries){
                    var line=Lexicon.CountryStatus(g.Key,v,vm.Total.Total);
                    dossier=new Dossier(line,null,line);
                }
                return new Entry(0, g.Key, apps ? AppName(g.Key) : history ? g.Key : Country(g.Key), history ? null : Picture(g.Key, apps), v.Down, v.Up, v.Total, ru, foreign.Total, v.Total - ru - foreign.Total, apps ? Stats.Share(foreign.Total, v.Total) : Stats.Share(v.Total, vm.Total.Total), vm.EntityPeak(g.Key),seconds>0?vm.Scale(v.Total)/seconds:null,vm.Scale(speeds.GetValueOrDefault(g.Key)), volume == 0 ? 0 : cost * o.Gb(foreign) / volume, dossier.Status,dossier.Score,dossier.Explanation, string.Join(", ", g.GroupBy(r => r.K.Country).OrderByDescending(c => c.SumV().Total).Take(3).Select(c => c.Key)),apps?o.Groups.GetValueOrDefault("app:"+g.Key,""):"");
            });
            items=items.Where(x=>filter.Match(x.Down,x.Up,x.Speed,x.Key!=""&&x.Key!="??",x.Foreign)
                && (exact!=null ? x.Key==exact : (x.Name+" "+x.Group+" "+x.Key+" "+x.Partners+" "+(o.Humor?x.Status:"")).Contains(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)));
            var ranked = (history ? items.OrderByDescending(x => x.Key) : items.OrderByDescending(x => apps ? x.Foreign : x.Total)).Select((x, i) => x with { Rank = i + 1 }).ToArray();
            if(apps && o.Level>=2 && o.Jokes.Apps)
            {
                for(int i=2;i<ranked.Length;i++)
                {
                    var item=ranked[i];
                    if(item.Status!=ranked[i-1].Status || item.Status!=ranked[i-2].Status)continue;
                    var alternative=item.Explanation.Split('\n').FirstOrDefault(line=>line.Length>0 && line!=item.Status && line!="—");
                    alternative??=Lexicon.Pick(Lexicon.Lines(item.Foreign>=1e9?"large":"small"),item.Key,1);
                    ranked[i]=item with{Status=alternative};
                }
            }
            leaders.Text=L("ListRows",ranked.Length);
            var scroll=FindScroll(grid);
            double offset=scroll?.VerticalOffset??0, horizontal=scroll?.HorizontalOffset??0;
            changing = true;
            {
                for(int i=0;i<ranked.Length;i++)
                {
                    if(i==source.Count) source.Add(ranked[i]);
                    else if(source[i]!=ranked[i]) source[i]=ranked[i];
                }
                while(source.Count>ranked.Length)source.RemoveAt(source.Count-1);
            }
            grid.SelectedItem = source.FirstOrDefault(x => x.Key == selected);
            if(grid.SelectedItem==null){info.Children.Clear();drawer.Visibility=Visibility.Collapsed;}
            else if(grid.SelectedItem is Entry refreshed && (drawer.Visibility!=Visibility.Visible || displayed!=refreshed.Total)) Details(refreshed);
            scroll?.ScrollToVerticalOffset(offset);
            scroll?.ScrollToHorizontalOffset(horizontal);
            changing = false;
            if (selectFirst && grid.Items.Count>0) { selectFirst=false; grid.SelectedIndex=0; }
        }

        grid.SelectionChanged += (_, _) =>
        {
            if(changing)return;
            if(grid.SelectedItem is not Entry entry){drawer.Visibility=Visibility.Collapsed;return;}
            Details(entry);
        };
        void Details(Entry entry)
        {
            displayed=entry.Total;
            var rows = vm.Web.Where(r => KeyOf(r) == entry.Key).ToArray();
            info.Children.Clear();
            drawer.Visibility=Visibility.Visible;
            var close=Btn("×",()=>grid.UnselectAll());
            close.ToolTip=L("DetailsClose");
            var list=Stack(Ends(Text(entry.Name,19,Ink,true),close),Text(vm.Size(entry.Total),25,Accent,true),
                Text("↓ "+vm.Size(entry.Down)+"      ↑ "+vm.Size(entry.Up),14,Muted),Divider());
            if(!apps && !history && entry.Status.Length>0 && o.Level>0 && o.Jokes.Countries)
                list.Children.Add(Text(entry.Status,15,Accent,true));
            var groups=rows.GroupBy(x=>x.At.Date).OrderBy(g=>g.Key).ToArray();
            if(groups.Length>1)list.Children.Add(Plot([L("Dashboard64")],[groups.Select(g=>g.SumV().Total/1e6).ToArray()],145,groups.Select(g=>g.Key.ToString("dd.MM")).ToArray()));
            list.Children.Add(Caption(L(apps?"Shell272":"Shell271")));
            foreach(var group in rows.GroupBy(r=>apps?r.K.Country:r.K.App).OrderByDescending(g=>g.SumV().Total))
            {
                var size=group.SumV().Total;
                var right=Text(vm.Size(size),13,Ink,true);
                right.ToolTip=L("FileBytes",size);
                var name=Text(apps?Country(group.Key):AppName(group.Key),14);
                name.ToolTip=name.Text;
                name.TextWrapping=TextWrapping.NoWrap;
                name.TextTrimming=TextTrimming.CharacterEllipsis;
                var image=new Image{Source=Picture(group.Key,!apps),Width=20,Height=20,Margin=M(5)};
                list.Children.Add(Ends(Row(image,name),right));
            }
            if(o.Humor && apps && o.Jokes.Apps)
                list.Children.Add(Text("Сатира · "+entry.Explanation,13,Muted));
            if(!history)list.Children.Insert(1,Btn("Подробная аналитика →",()=>OpenEntity(apps?1:2,entry.Key),true));
            info.Children.Add(Card(list));
        }
        Refresh();
        search.TextChanged += (_, _) => Refresh();
        updates.Add(()=>Refresh());
        grid.MouseDoubleClick+=(_,_)=>{if(!history && grid.SelectedItem is Entry row)OpenEntity(apps?1:2,row.Key);};
        var tools=Line(Glyph(0xe721,Muted),search,leaders);
        var export=ExportMenu(grid);
        var tip=Text(L("Tables320")+"  "+L("UnitsHint"),12,Muted);
        tip.ToolTip=apps?L("Tables318") + (o.Humor?L("Tables319"):""):L("ColumnTip");

        if(!history)Add(Text("Средняя за время наблюдения. Пик — максимум измеренных секунд с 0.12.0. Прочерк — нет замеров.",12,Muted));
        Add(Ends(tools,export),GridFilters(grid,tableKey,()=>Refresh(true),search));
        Fill(dock,310);
        Add(tip);
    }
}
