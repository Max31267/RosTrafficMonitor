namespace RTN;
partial class Shell
{
    Border Leaders(int target)
    {
        bool apps=target==1,sites=target==11;
        string title=NeutralPages[target]+(sites?"  ·  "+SitePeriod:"");
        var list=Stack(Ends(Text(title,17,Ink,true),Btn(L("More")+"  ›",()=>Go(target))));
        var names=new TextBlock[5];
        var sizes=new TextBlock[5];
        var icons=new Image[5];
        var stripes=new ProgressBar[5];
        for(int i=0;i<5;i++)
        {
            names[i]=Text("",14,Ink,true);
            names[i].TextWrapping=TextWrapping.NoWrap;
            names[i].TextTrimming=TextTrimming.CharacterEllipsis;
            sizes[i]=Text("",14,Muted);
            icons[i]=new Image{Height=20,Width=20,Stretch=Stretch.Uniform,Margin=M(5)};
            stripes[i]=new ProgressBar{Maximum=100,Style=(Style)FindResource("RtnProgress"),Height=3,
                Margin=new(5,0,6,6),Foreground=sites?Tone(3):apps?Tone(1):Accent};
            var label=sites?(UIElement)Glyph(0xe71b,Muted):icons[i];
            list.Children.Add(Stack(Ends(Row(label,names[i]),sizes[i]),stripes[i]));
        }

        long version=-1;
        SiteMeter.Item[]? lastSites=null;
        bool loadingSites=false;
        void Populate()
        {
            if(!sites && version==vm.Version)return;
            if(sites && lastSites==periodSites && loadingSites==siteBusy && version==vm.Version)return;
            lastSites=periodSites;loadingSites=siteBusy;
            version=vm.Version;
            var top=sites?periodSites.Where(s=>s.Name.Length!=0).Select(s=>(Key:s.Name,Bytes:s.Total.Total)).OrderByDescending(x=>x.Bytes).Take(5).ToArray()
                :vm.Web.Where(r=>apps||r.Cat!=2).GroupBy(r=>apps?r.K.App:r.K.Country)
                    .Select(g=>(Key:g.Key,Bytes:g.SumV().Total)).OrderByDescending(x=>x.Bytes).Take(5).ToArray();
            for(int i=0;i<5;i++)
            {
                bool has=i<top.Length;
                list.Children[i+1].Visibility=has||i==0?Visibility.Visible:Visibility.Collapsed;
                stripes[i].Visibility=has?Visibility.Visible:Visibility.Collapsed;
                var key=has?top[i].Key:"";
                names[i].Text=has?(sites?key:apps?AppName(key):Country(key)):L(vm.Loading || sites && siteBusy?"WaitingForData":"Charts28");
                names[i].ToolTip=names[i].Text;
                sizes[i].Text=has?vm.Size(top[i].Bytes):"";
                if(has)
                {
                    if(!sites) icons[i].Source=Picture(key,apps);
                    sizes[i].ToolTip=L("FileBytes",top[i].Bytes);
                    stripes[i].Value=Stats.Share(top[i].Bytes,top[0].Bytes);
                }
            }
        }
        Populate();
        updates.Add(Populate);
        return Card(list);
    }
}
