using System.Windows.Data;
namespace RTN;

sealed class TableFilter
{
    public HashSet<string> Hidden { get; set; } = [];
    public bool Fit {get;set;}=true;
    public string[] Order {get;set;}=[];
    public Dictionary<string,double> Widths {get;set;}=new();
    public string Sort {get;set;}="";
    public bool Desc {get;set;}
    public int Minimum { get; set; }
    public int Direction { get; set; }
    public bool Active { get; set; }
    public bool Known { get; set; }
    public bool Foreign { get; set; }
    public bool Cdn { get; set; }
    public static readonly long[] Thresholds = [0,100_000,1_000_000,10_000_000,100_000_000,1_000_000_000];
    public bool Match(long down,long up,double speed,bool known=true,long foreign=0,bool cdn=false)
        => down+up>=Thresholds[Math.Clamp(Minimum,0,Thresholds.Length-1)]
        && (Direction!=1||down>0) && (Direction!=2||up>0) && (!Active||speed>0)
        && (!Known||known) && (!Foreign||foreign>0) && (!Cdn||cdn);
    public bool Applied => Minimum!=0||Direction!=0||Active||Known||Foreign||Cdn;
}

partial class Shell
{
    TableFilter PreferencesFor(string key)
    {
        if(!o.Tables.TryGetValue(key,out var f))
        {
            o.Tables[key]=f=new();
            if(key=="apps")f.Hidden.UnionWith(["Unknown","Speed"]);
            if(key=="countries")f.Hidden.UnionWith(["Key","Speed"]);
            if(key=="sites")f.Hidden.Add("RateSort");
        }
        return f;
    }

    Style Wrapped(string field)
    {
        var style=new Style(typeof(TextBlock));
        style.Setters.Add(new Setter(TextBlock.TextWrappingProperty,field=="Status"?TextWrapping.Wrap:TextWrapping.NoWrap));
        style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis));
        style.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center));
        style.Setters.Add(new Setter(FrameworkElement.MarginProperty,new Thickness(0,5,3,5)));
        style.Setters.Add(new Setter(FrameworkElement.ToolTipProperty,new Binding(field)));
        return style;
    }

    UIElement GridFilters(DataGrid grid,string key,Action refresh,TextBox search)
    {
        var fields=new List<(string id,string title,Action<bool> show)>();
        foreach(var c in grid.Columns)
        {
            var id=c.SortMemberPath;
            if(id is "Name" or "TitleSort")continue;
            if(string.IsNullOrEmpty(id))id=c.Header==null?"Icon":"Bar";
            var title=id switch{"Icon"=>L("IconColumn"),"Bar"=>L("ShareBar"),"Rank"=>L("RankColumn"),_=>c.Header?.ToString()??id};
            fields.Add((id,title,visible=>c.Visibility=visible?Visibility.Visible:Visibility.Collapsed));
        }
        var filter=PreferencesFor(key);
        var fit=WireTable(grid,filter);
        return Filters(key,fields,refresh,search,fit);
    }

    UIElement Filters(string key,List<(string id,string title,Action<bool> show)> fields,Action refresh,TextBox? search=null,Action<bool>? fit=null)
    {
        var f=PreferencesFor(key);
        var panel=new Expander{Margin=M(5),HorizontalContentAlignment=HorizontalAlignment.Stretch};
        void Update()
        {
            if(fit!=null)fit(false);
            else foreach(var field in fields) field.show(!f.Hidden.Contains(field.id));
            int hidden=fields.Count(x=>f.Hidden.Contains(x.id));
            panel.Header=L("FilterHeader")+(f.Applied?"   •   "+L("Filtered"):"")+(hidden>0?"   ·   "+L("HiddenCount",hidden):"");
            refresh();
        }
        void Save(){o.Save();Update();}
        void Build()
        {
            var columns=Line();
            foreach(var item in fields)
            {
                var check=Flag(item.title,!f.Hidden.Contains(item.id),on=>{
                    if(on)f.Hidden.Remove(item.id);else f.Hidden.Add(item.id);
                    Update();
                });
                check.Margin=M(2);
                columns.Children.Add(check);
            }
            var options=Line(Text(L("FilterMin"),13,Muted),
                Pick([L("AnyVolume"),"100 КБ","1 МБ","10 МБ","100 МБ","1 ГБ"],f.Minimum,i=>{f.Minimum=i;Save();}),
                Pick([L("AnyDirection"),L("HasDown"),L("HasUp")],f.Direction,i=>{f.Direction=i;Save();}));
            if(key!="history")options.Children.Add(Flag(L("ActiveOnly"),f.Active,v=>{f.Active=v;Update();}));
            if(key!="history")options.Children.Add(Flag(L("KnownOnly"),f.Known,v=>{f.Known=v;Update();}));
            if(key!="sites")options.Children.Add(Flag(L("ForeignOnly"),f.Foreign,v=>{f.Foreign=v;Update();}));
            if(key=="sites")options.Children.Add(Flag(L("CdnOnly"),f.Cdn,v=>{f.Cdn=v;Update();}));
            if(fit!=null)options.Children.Add(Flag(L("FitColumns"),f.Fit,v=>{f.Fit=v;Update();}));
            var commands=Line(Btn(L("AllColumns"),()=>{f.Hidden.Clear();f.Fit=false;Build();Save();}),
                Btn(L("ResetFilters"),()=>{
                    f.Hidden.Clear();f.Minimum=f.Direction=0;
                    f.Widths.Clear();f.Order=[];f.Sort="";f.Fit=false;
                    fit?.Invoke(true);
                    f.Active=f.Known=f.Foreign=f.Cdn=false;
                    if(search!=null)search.Clear();
                    Build();Save();
                }));
            panel.Content=Stack(options,Divider(),Text(L("VisibleColumns"),14,Ink,true),columns,commands);
            if(fit!=null)((StackPanel)panel.Content).Children.Add(Text(L("FitHint"),12,Muted));
        }
        Build();Update();
        return panel;
    }
}
