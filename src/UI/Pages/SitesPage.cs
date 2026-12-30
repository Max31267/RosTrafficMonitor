namespace RTN;
partial class Shell
{
    void SitesPage()
    {
        var filter=PreferencesFor("sites");
        var search=Search(CurrentPage.Search,L("SiteFilter"));
        var grid=new DataGrid
        {
            IsReadOnly=true, AutoGenerateColumns=false, CanUserAddRows=false,
            HeadersVisibility=DataGridHeadersVisibility.Column, RowHeight=42,
            MinHeight=140,Background=PanelBrush,Foreground=Ink,BorderThickness=M(0)
        };
        StyleTable(grid);
        void Column(string title,string field,int width)
        {
            grid.Columns.Add(new DataGridTextColumn
            {
                Header=title,ElementStyle=field is "Category" or "Title" or "Provider" or "Satire"?Wrapped(field):NumberCell(field+"Sort",field is "Down" or "Up" or "Total"),Binding=new System.Windows.Data.Binding(field),
                SortMemberPath=field+"Sort",Width=new DataGridLength(width,DataGridLengthUnitType.Star),MinWidth=field=="Title"?172:field=="Satire"?235:108
            });
        }
        Column(L("SiteTitle"),"Title",22);
        Column("Категория","Category",17);
        Column("CDN","Provider",17);
        Column("Пик","Peak",15);
        Column("Средняя","Average",15);
        Column(L("SiteReceived"),"Down",14);
        Column(L("SiteSent"),"Up",14);
        Column(L("SiteTotal"),"Total",15);
        bool jokes=o.Level>=2 && o.Jokes.Sites;
        if(jokes)Column("Сатира","Satire",30);
        Column(L("SiteSpeed"),"Rate",18);
        var summary=Text("",16,Accent,true);
        void Refresh()
        {
            var data=periodSites;
            long total=data.Sum(x=>x.Total.Total);
            long known=data.Where(x=>x.Name!="").Sum(x=>x.Total.Total);
            summary.Text=siteBusy && data.Length==0?"Загрузка сайтов…":SitePeriod+SiteStatus+"  ·  "+vm.Size(total)+"   /   Распознано "+Pct(Stats.Share(known,total))+"  "+engine.ArchiveError;
            var sorting=grid.Items.SortDescriptions.ToArray();
            var scroll=VisualTreeHelper.GetChildrenCount(grid)>0?FindScroll(grid):null;
            double offset=scroll?.VerticalOffset??0, horizontal=scroll?.HorizontalOffset??0;
            grid.ItemsSource=data.Where(x=>filter.Match(x.Total.Down,x.Total.Up,x.Speed.Total,x.Name!="",cdn:x.Cdn!="")).OrderBy(x=>x.Name=="").ThenByDescending(x=>x.Total.Total)
                .Select(x=>new {
                    Title=x.Name==""?L("SiteUnknown"):x.Name,TitleSort=x.Name,
                    Satire=jokes?Lexicon.Service(x.Name):"",SatireSort=jokes?Lexicon.Service(x.Name):"",
                    Category=Category(x),CategorySort=Category(x),
                    Provider=x.Cdn==""?"—":x.Cdn,ProviderSort=x.Cdn,
                    Down=vm.Size(x.Total.Down),DownSort=x.Total.Down,
                    Up=vm.Size(x.Total.Up),UpSort=x.Total.Up,
                    Total=vm.Size(x.Total.Total),TotalSort=x.Total.Total,
                    Peak=vm.SpeedText(x.Peak),PeakSort=x.Peak,Average=x.Average<0?"—":vm.SpeedText(x.Average),AverageSort=x.Average,
                    Rate=vm.IncludesNow?vm.SpeedText(x.Speed.Total):"—",RateSort=x.Speed.Total
                }).Where(x=>(x.Title+" "+x.Category+" "+x.Provider).Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)).ToArray();
            foreach(var order in sorting)grid.Items.SortDescriptions.Add(order);
            scroll?.ScrollToVerticalOffset(offset);
            scroll?.ScrollToHorizontalOffset(horizontal);
        }
        grid.MouseDoubleClick+=(_,_)=>{
            if(grid.SelectedItem is {} item && item.GetType().GetProperty("TitleSort")?.GetValue(item) is string name)OpenEntity(11,name);
        };
        Refresh();updates.Add(Refresh);
        search.TextChanged+=(_,_)=>Refresh();
        var providers=Text("",14,Muted);
        void Summarize()
        {
            providers.Text=string.Join("    ·    ",periodSites.Where(x=>x.Cdn!="").GroupBy(x=>x.Cdn)
                .OrderByDescending(g=>g.Sum(x=>x.Total.Total)).Take(8).Select(g=>g.Key+"  "+vm.Size(g.Sum(x=>x.Total.Total))));
        }
        var cdn=new Expander{Header="Провайдеры CDN · по сервисам",Content=providers};
        cdn.Expanded+=(_,_)=>Summarize();
        updates.Add(()=>{if(cdn.IsExpanded)Summarize();});
        Add(cdn);
        var help=new Expander{Header=L("SiteFilter"),Content=Stack(Text(L("SiteExplanation"),13,Muted),Text(SitePrivacy,13,Muted)),Margin=M(5)};
        Add(Ends(Line(Glyph(0xe721,Muted),search,summary),Btn("Очистить все сайты",()=>{if(ConfirmSiteClear()){engine.ClearSites();Go(11);}})),
            Text("Двойной щелчок по строке открывает аналитику сервиса",13,Muted),GridFilters(grid,"sites",Refresh,search));
        Fill(WithEmptyState(grid),200);
        Add(help);
    }

    static ScrollViewer? FindScroll(DependencyObject node)
    {
        if(node is ScrollViewer scroll)return scroll;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
            if(FindScroll(VisualTreeHelper.GetChild(node,i)) is {} result)return result;
        return null;
    }
}
