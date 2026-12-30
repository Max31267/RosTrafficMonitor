using System.Windows.Data;
using System.Windows.Controls.Primitives;
using System.ComponentModel;

namespace RTN;

sealed class ByteDisplay(Dashboard vm) : IValueConverter
{
    public object Convert(object value,Type type,object parameter,CultureInfo culture)
        => value is long bytes?parameter is "raw"?L("FileBytes",bytes):vm.Size(bytes):"—";
    public object ConvertBack(object value,Type type,object parameter,CultureInfo culture)
        => Binding.DoNothing;
}

partial class Shell
{
    static string ColumnId(DataGridColumn c) => !string.IsNullOrEmpty(c.SortMemberPath)
        ? c.SortMemberPath : c.Header==null?"Icon":"Bar";

    static int Priority(string id)=>id switch
    {
        "Name" or "TitleSort" or "Total" or "TotalSort"=>0,
        "Peak" or "PeakSort"=>1,
        "Icon" or "Down" or "DownSort" or "Up" or "UpSort"=>1,
        "Average" or "AverageSort" or "Foreign" or "ProviderSort" or "Share"=>2,
        "Partners" or "Ru" or "Rank"=>3,
        "Status" or "SatireSort" or "Score"=>2,
        "Cost" or "Key"=>4,
        _=>5
    };

    Action<bool> WireTable(DataGrid grid,TableFilter prefs)
    {
        var cols=grid.Columns.ToArray();
        var original=cols.ToDictionary(ColumnId,c=>c.Width);
        var state=CurrentPage;
        bool applying=false;
        void Restore(bool reset)
        {
            applying=true;
            var order=prefs.Order.Concat(cols.Select(ColumnId)).Distinct();
            int pos=0;
            foreach(string id in order)
            {
                var c=cols.FirstOrDefault(x=>ColumnId(x)==id);
                if(c==null)continue;
                c.DisplayIndex=pos++;
                c.Width=prefs.Widths.TryGetValue(id,out var width) && double.IsFinite(width)
                    ? new DataGridLength(Math.Clamp(width,c.MinWidth,1600)):original[id];
            }
            grid.Items.SortDescriptions.Clear();
            foreach(var c in cols)c.SortDirection=null;
            if(!reset && prefs.Sort!="" && cols.FirstOrDefault(x=>x.SortMemberPath==prefs.Sort) is {} sorted)
            {
                var direction=prefs.Desc?ListSortDirection.Descending:ListSortDirection.Ascending;
                sorted.SortDirection=direction;
                grid.Items.SortDescriptions.Add(new(prefs.Sort,direction));
            }
            applying=false;
        }

        void Fit(bool reset)
        {
            if(reset)Restore(true);
            double available=grid.ActualWidth-24;
            bool limit=prefs.Fit && available>100;
            applying=true;
            bool country=page==2 && limit;
            int Rank(string name)=>country && name is "Status" or "Share" ? 1 : Priority(name);
            double preferred=cols.Where(c=>!prefs.Hidden.Contains(ColumnId(c))).Sum(c=>
                prefs.Widths.TryGetValue(ColumnId(c),out var saved)?Math.Max(saved,c.MinWidth):c.MinWidth);
            bool squeeze=country && preferred>available;
            foreach(var c in cols.OrderBy(c=>Rank(ColumnId(c))).ThenBy(c=>c.DisplayIndex))
            {
                string id=ColumnId(c);
                if(country && squeeze && c.CanUserResize)
                    c.Width=new DataGridLength(id is "Name" or "Status"?2:1,DataGridLengthUnitType.Star);
                else if(country && prefs.Widths.TryGetValue(id,out var saved) && double.IsFinite(saved))
                    c.Width=new DataGridLength(Math.Clamp(saved,c.MinWidth,1600));
                double width=c.Width.IsAbsolute?Math.Max(c.Width.Value,c.MinWidth):c.MinWidth;
                bool show=id is "Name" or "TitleSort"
                    || !prefs.Hidden.Contains(id) && (!limit || Priority(id)==0 || available>=width);
                c.Visibility=show?Visibility.Visible:Visibility.Collapsed;
                if(show)available-=width;
            }
            applying=false;
        }

        Restore(false);
        grid.SizeChanged+=(_,e)=>{if(e.WidthChanged)Fit(false);};
        grid.ColumnReordered+=(_,_)=>{
            if(applying)return;
            prefs.Order=cols.OrderBy(c=>c.DisplayIndex).Select(ColumnId).ToArray();
            Safe(o.Save);
        };
        Dictionary<DataGridColumn,double>? before=null;
        grid.AddHandler(Thumb.DragStartedEvent,new DragStartedEventHandler((_,e)=>{
            if(e.OriginalSource is Thumb {TemplatedParent:DataGridColumnHeader})
                before=cols.ToDictionary(c=>c,c=>c.ActualWidth);
        }),true);
        grid.AddHandler(Thumb.DragCompletedEvent,new DragCompletedEventHandler((_,e)=>{
            if(applying || e.OriginalSource is not Thumb {TemplatedParent:DataGridColumnHeader})return;
            foreach(var c in cols)
                if(c.CanUserResize && c.Visibility==Visibility.Visible && (c.Width.IsAbsolute || (before!=null && Math.Abs(c.ActualWidth-before[c])>1)))
                    prefs.Widths[ColumnId(c)]=c.ActualWidth;
            before=null;
            Safe(o.Save);
            Fit(false);
        }),true);
        grid.Sorting+=(_,e)=>{
            e.Handled=true;
            string id=e.Column.SortMemberPath;
            if(string.IsNullOrEmpty(id))return;
            prefs.Desc=e.Column.SortDirection==ListSortDirection.Ascending;
            prefs.Sort=id;
            var dir=prefs.Desc?ListSortDirection.Descending:ListSortDirection.Ascending;
            using(grid.Items.DeferRefresh())
            {
                grid.Items.SortDescriptions.Clear();
                grid.Items.SortDescriptions.Add(new(id,dir));
            }
            foreach(var c in cols)c.SortDirection=c==e.Column?dir:null;
            Safe(o.Save);
        };
        bool moved=false;
        grid.Loaded+=(_,_)=>{
            if(FindScroll(grid) is not {} scroll)return;
            void Move(){
                if(moved || grid.Items.Count==0)return;
                moved=true;
                scroll.ScrollToVerticalOffset(state.ListScroll);
            }
            Move();
            if(!moved)state.Updates.Add(Move);
            state.Cleanup.Add(()=>state.ListScroll=scroll.VerticalOffset);
        };
        return Fit;
    }

    Style NumberCell(string property,bool bytes)
    {
        var style=new Style(typeof(TextBlock));
        style.Setters.Add(new Setter(TextBlock.TextAlignmentProperty,TextAlignment.Right));
        style.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center));
        style.Setters.Add(new Setter(FrameworkElement.MarginProperty,new Thickness(5,2,12,2)));
        style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis));
        style.Setters.Add(new Setter(FrameworkElement.ToolTipProperty,new Binding(property){Converter=bytes?new ByteDisplay(vm):null,ConverterParameter="raw"}));
        if(property is "Total" or "TotalSort")style.Setters.Add(new Setter(TextBlock.FontWeightProperty,FontWeights.SemiBold));
        return style;
    }

    DataGridTemplateColumn Partners()
    {
        var flags=new FrameworkElementFactory(typeof(StackPanel));
        flags.SetValue(StackPanel.OrientationProperty,Orientation.Horizontal);
        flags.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);
        flags.AddHandler(FrameworkElement.LoadedEvent,new RoutedEventHandler((sender,_)=>{
            var panel=(StackPanel)sender;
            void Render(){
                var value=(panel.DataContext as Entry)?.Partners??"";
                if(value==panel.Tag as string)return;
                panel.Tag=value;
                panel.Children.Clear();
                foreach(var code in value.Split(", ",StringSplitOptions.RemoveEmptyEntries))
                {
                    if(Picture(code,false) is {} flag)
                        panel.Children.Add(new Image{Source=flag,Width=24,Height=17,Stretch=Stretch.Uniform,Margin=new(3,0,3,0),ToolTip=Country(code)});
                    else panel.Children.Add(Text(code,12,Muted));
                }
            }
            if(panel.Tag==null)panel.DataContextChanged+=(_,_)=>Render();
            Render();
        }));
        return new DataGridTemplateColumn{Header=L("Shell272"),SortMemberPath="Partners",MinWidth=118,
            CellTemplate=new DataTemplate{VisualTree=flags}};
    }

    TextBox Search(string start,string label)
    {
        var box=new TextBox{Text=start,Background=Surface,Foreground=Ink,Width=216,Margin=M(4),ToolTip=label,VerticalContentAlignment=VerticalAlignment.Center};
        System.Windows.Automation.AutomationProperties.SetName(box,label);
        var state=CurrentPage;
        box.TextChanged+=(_,_)=>state.Search=box.Text;
        return box;
    }
}
