namespace RTN;

partial class Shell
{
    SiteMeter.Item[] periodSites=[];
    List<SiteHistory.Sample> activity=[];
    string SitePeriod=>vm.Period==8?$"{vm.From:d} – {vm.To:d}":PeriodLabels[vm.Period];
    long nextSiteRead;
    double siteSeconds;
    CancellationTokenSource? siteCancel;
    sealed record CachedSites(SiteHistory.Result Data,long Stamp);
    int siteGeneration;
    bool siteBusy;
    string SiteStatus="";
    (long from,long end,int period,string? detail)? siteRange;

    void ForgetSites()
    {
        siteCancel?.Cancel();siteCancel?.Dispose();siteCancel=null;
        siteGeneration++;
        siteSeconds=0;
        siteRange=null;
        siteBusy=false;
        nextSiteRead=0;
        periodSites=[];
        activity=[];
        SiteStatus="";
    }

    async void RefreshSites()
    {
        var detail=entity is {kind:11} item ? item.key : null;
        var begin=vm.Begin-vm.Begin%60;
        var end=vm.Until;
        var range=(begin,end>vm.S.Time?long.MaxValue:end,page==12?8:vm.Period,detail);
        if(siteRange!=range)
        {
            ForgetSites();
            siteRange=range;
            SiteStatus=" · Загрузка…";
        }
        if(siteBusy || Environment.TickCount64<nextSiteRead)return;
        var cache=vm.history.Cache;
        var key=("sites",range,engine.CacheGeneration);
        if(detail==null && nextSiteRead==0 && cache.Lookup<CachedSites>(key) is {} previous)
        {
            periodSites=previous.Data.Items;
            siteSeconds=previous.Data.Seconds;
            SiteStatus=previous.Data.Partial?" · Есть сеансовые агрегаты":"";
            if(!vm.IncludesNow || Environment.TickCount64-previous.Stamp<4000)
            {
                nextSiteRead=vm.IncludesNow?previous.Stamp+4000:long.MaxValue;
                return;
            }
        }
        siteCancel?.Dispose();siteCancel=new();
        var cancel=siteCancel.Token;
        siteBusy=true;
        var generation=siteGeneration;
        bool sessionOnly=page!=12 && vm.Period==0;
        try
        {
            var result=await Task.Run(()=>engine.ReadSites(begin,end,sessionOnly,detail,cancel),cancel);
            if(generation!=siteGeneration)return;
            var live=engine.Sites.Items.ToDictionary(x=>x.Name,x=>x.Speed);
            periodSites=vm.IncludesNow?result.Items.Select(x=>x with{Speed=live.GetValueOrDefault(x.Name)}).ToArray():result.Items;
            siteSeconds=result.Seconds;
            if(detail==null)
            {
                var copy=result with{Items=periodSites};
                cache.Replace(key,new CachedSites(copy,Environment.TickCount64),512+periodSites.Sum(s=>160L+2L*(s.Name.Length+s.Cdn.Length)));
            }
            activity=result.Activity;
            SiteStatus=result.Partial?" · Есть сеансовые агрегаты":"";
            nextSiteRead=vm.IncludesNow?Environment.TickCount64+4000:long.MaxValue;
        }
        catch(Exception ex)
        {
            if(generation==siteGeneration)
            {
                SiteStatus=" · Ошибка чтения "+ex.GetType().Name;
                nextSiteRead=Environment.TickCount64+10000;
            }
        }
        finally
        {
            if(generation==siteGeneration)
            {
                siteBusy=false;
                if(!quitting && IsVisible && !vm.Loading)
                    Safe(()=>{foreach(var refresh in updates.ToArray())refresh();});
            }
        }
    }

    void ActivityPanel()
    {
        var list=new ListBox{Height=260,Background=Surface,Foreground=Ink};
        var status=Text("",13,Muted);
        List<SiteHistory.Sample>? last=null;
        void Render()
        {
            status.Text=$"{SitePeriod} · интервалов {activity.Count}{SiteStatus}";
            if(last==activity)return;
            last=activity;
            int selected=list.SelectedIndex;
            list.ItemsSource=activity.Select(x=>$"{Local(x.First):dd.MM.yyyy HH:mm:ss} – {Local(x.Last):HH:mm:ss}     ↓ {vm.Size(x.Bytes.Down)}     ↑ {vm.Size(x.Bytes.Up)}     {x.Cdn}"+(x.Partial?"  ·  сеансовая сводка":"")).ToArray();
            if(selected>=0 && selected<activity.Count)list.SelectedIndex=selected;
        }
        Render();updates.Add(Render);
        Add(Card(Ends(Text("Сетевая активность за период",17,Ink,true),Btn("Обновить",()=>{nextSiteRead=0;RefreshSites();})),status,list));
    }
}
