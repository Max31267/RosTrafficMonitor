using System.Windows.Data;
using System.Windows.Media.Imaging;
using System.ComponentModel;

namespace RTN;
partial class Shell
{
    string query = "";
    sealed record Entry(int Rank, string Key, string Name, ImageSource? Icon, long Down, long Up, long Total, long Ru, long Foreign, long Unknown, double Share, double Speed, decimal Cost, string Status, string Partners);
    readonly Dictionary<string, ImageSource?> icons = new();
    ImageSource? Picture(string key, bool app)
    {
        if (icons.TryGetValue(key, out var icon))
            return icon;
        try
        {
            if (app && key.Length>0)
            {
                using var proc = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(key)).FirstOrDefault();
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

        return icons[key] = icon;
    }

    void Table()
    {
        bool apps = page == 1, history = page == 4;
        var tableKey=apps?"apps":history?"history":"countries";
        var filter=PreferencesFor(tableKey);
        var search = new TextBox
        {
            Text = query,
            Width = 255,
            Margin = M(5)
        };
        query = "";
        var leaders = Text("", 16, Accent, true);
        var grid = new DataGrid
        {
            IsReadOnly = true,
            AutoGenerateColumns = false,
            CanUserAddRows = false,
            SelectionMode = DataGridSelectionMode.Single,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            Height = 425,
            Background = PanelBrush,
            Foreground = Ink,
            RowHeight = 38,
            BorderThickness = M(0)
        };
        StyleTable(grid);
        grid.ColumnWidth=new DataGridLength(1,DataGridLengthUnitType.Star);
        void Col(string title,string prop,string? format=null)
        {
            var c=new DataGridTextColumn{Header=title,Binding=new Binding(prop){StringFormat=format},SortMemberPath=prop,
                MinWidth=prop switch {"Name"=>180,"Status"=>248,"Rank" or "Key"=>60,"Partners"=>132,_=>108}};
            if(prop is "Name" or "Status" or "Partners") c.ElementStyle=Wrapped(prop);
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
            grid.Columns.Add(new DataGridTemplateColumn { MinWidth=60, CanUserResize=false, CellTemplate = new DataTemplate { VisualTree = img } });
        }

        if (apps)
            Col("№", "Rank");
        Col(history ? L("Tables298") : apps ? L("Tables299") : L("Tables300"), "Name");
        if (!apps && !history)
            Col(L("Tables301"), "Key");
        if (apps)
        {
            if(o.Humor) Col(L("Tables311"),"Status");
            Col(L("Tables302"), "Foreign", "N0");
            Col(L("Tables303"), "Ru", "N0");
            Col(L("Tables304"), "Unknown", "N0");
        }

        Col(L("Tables305"), "Total", "N0");
        Col(L("Tables306"), "Down", "N0");
        Col(L("Tables307"), "Up", "N0");
        if (!history)
            Col(o.Bits ? L("Desktop111") : L("Tables308"), "Speed", "N3");
        Col(apps ? L("Tables309") : L("Tables310"), "Share", "N2");
        var bar = new FrameworkElementFactory(typeof(ProgressBar));
        bar.SetBinding(ProgressBar.ValueProperty, new Binding("Share"));
        bar.SetValue(HeightProperty, 6d);
        bar.SetValue(WidthProperty, 84d);bar.SetValue(Control.ForegroundProperty,Accent);
        grid.Columns.Add(new DataGridTemplateColumn { Header = "", CellTemplate = new DataTemplate { VisualTree = bar } });
        if (apps)
        {
            Col("≈ ₽", "Cost", "N4");
            Col(L("Shell272"), "Partners");

        }

        grid.Columns[0].Width=new DataGridLength(history?180:60);
        if(apps)grid.Columns[1].Width=new DataGridLength(60);
        if(!history)grid.FrozenColumnCount=apps?3:2;
        var info = Stack();
        bool changing = false;
        string KeyOf(Row r) => apps ? r.K.App : history ? r.At.ToString("yyyy-MM-dd HH:00") : r.K.Country;
        var source=new System.Collections.ObjectModel.ObservableCollection<Entry>();
        grid.ItemsSource=source;
        bool selectFirst=search.Text.Length>0;
        long displayed=-1;
        long lastVersion=-1;
        string? lastSearch=null;
        void Refresh(bool force=false)
        {
            if (!force && lastVersion==vm.Version && lastSearch==search.Text && history) return;
            if(vm.Loading)return;
            lastSearch=search.Text;
            lastVersion=vm.Version;
            var selected = (grid.SelectedItem as Entry)?.Key;

            var speeds = vm.S.Live.Web().GroupBy(KeyOf).ToDictionary(g => g.Key, g => g.SumV().Total);
            var cost = apps ? vm.PeriodCost() : 0;
            decimal volume = o.Gb(vm.Amount[1]);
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
                return new Entry(0, g.Key, apps ? AppName(g.Key) : history ? g.Key : Country(g.Key), history ? null : Picture(g.Key, apps), v.Down, v.Up, v.Total, ru, foreign.Total, v.Total - ru - foreign.Total, apps ? Stats.Share(foreign.Total, v.Total) : Stats.Share(v.Total, vm.Total.Total), vm.Scale(speeds.GetValueOrDefault(g.Key)), volume == 0 ? 0 : cost * o.Gb(foreign) / volume, status, string.Join(", ", g.GroupBy(r => r.K.Country).OrderByDescending(c => c.SumV().Total).Take(3).Select(c => c.Key)));
            });
            items=items.Where(x=>filter.Match(x.Down,x.Up,x.Speed,x.Key!=""&&x.Key!="??",x.Foreign)
                && (x.Name+" "+x.Key+" "+x.Partners+" "+(o.Humor?x.Status:"")).Contains(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase));
            var ranked = (history ? items.OrderByDescending(x => x.Key) : items.OrderByDescending(x => apps ? x.Foreign : x.Total)).Select((x, i) => x with { Rank = i + 1 }).ToArray();
            leaders.Text = ranked.Length == 0 ? L("Charts28") : apps ? string.Join("      ", ranked.Where(x => x.Foreign > 0).Take(3).Select(x => x.Rank + "   " + x.Name + "   " + vm.Size(x.Foreign))) : "";
            leaders.Visibility=string.IsNullOrEmpty(leaders.Text)?Visibility.Collapsed:Visibility.Visible;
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
            if(grid.SelectedItem==null)info.Children.Clear();
            else if(grid.SelectedItem is Entry refreshed && displayed!=refreshed.Total) Details(refreshed);
            scroll?.ScrollToVerticalOffset(offset);
            scroll?.ScrollToHorizontalOffset(horizontal);
            changing = false;
            if (selectFirst && grid.Items.Count>0) { selectFirst=false; grid.SelectedIndex=0; }
        }

        grid.SelectionChanged += (_, _) =>
        {
            if (changing || grid.SelectedItem is not Entry entry)
                return;
            Details(entry);
        };
        void Details(Entry entry)
        {
            displayed=entry.Total;
            var rows = vm.Web.Where(r => KeyOf(r) == entry.Key).ToArray();
            info.Children.Clear();
            var groups = rows.GroupBy(r => r.At.Date).OrderBy(g => g.Key).ToArray();
            info.Children.Add(Card(Text(entry.Name + "   ·   " + vm.Size(entry.Total), 18, Ink, true), Split(Ring(() => rows, 165, false), Plot([L("Dashboard64")], [groups.Select(g => g.SumV().Total / 1e6).ToArray()], 170, groups.Select(g => g.Key.ToString("dd.MM")).ToArray())), Text(string.Join("\n", rows.GroupBy(r => apps ? Country(r.K.Country) : AppName(r.K.App)).OrderByDescending(g => g.SumV().Total).Select(g => g.Key + "   ·   " + vm.Size(g.SumV().Total))))));
        }
        Refresh();
        search.TextChanged += (_, _) => Refresh();
        updates.Add(()=>Refresh());
        Add(Ends(Line(Glyph(0xe721,Muted),Text(L("Tables317")), search),Line(Btn("CSV", () => Export(false)), Btn("JSON", () => Export(true)))), leaders);
        if (apps)
            Add(Text(L("Tables318") + (o.Humor ? L("Tables319") : ""), 13, Muted));
        Add(GridFilters(grid,tableKey,()=>Refresh(true),search),WithEmptyState(grid), Text(L("Tables320"), 12, Muted), info);
    }
}
