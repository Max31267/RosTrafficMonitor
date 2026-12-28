namespace RTN;
sealed class Journal
{
    public Dictionary<int, DateTime> Won { get; set; } = new();
    public HashSet<string> Notices { get; set; } = [];
    public List<string> History { get; set; } = [];

    public void Save() => Atomic(FileAt("journal.json"), this);

    public void Notice(string text, Options o, Forms.NotifyIcon tray, ref long lastNotice)
    {
        History.Insert(0, DateTime.Now.ToString("g") + "   ·   " + text);
        if (History.Count > 200) History.RemoveRange(200,History.Count-200);
        Save();
        if (o.Quiet || DesktopStatus.Full() || Now-lastNotice < 60) return;
        lastNotice=Now;
        tray.ShowBalloonTip(4500,L("Desktop95"),text,Forms.ToolTipIcon.None);
    }
}

partial class Shell
{
    Journal state = Load<Journal>("journal.json");
    NotificationService notifications = new();
    long lastNotice;
    List<Goal> Goals() => AchievementService.Goals(vm,o);

    void Notice(string text) => state.Notice(text,o,tray,ref lastNotice);

    int rewardFilter, journalFilter;
    static readonly int[] awardIcons=[0xe701,0xe774,0xe80f,0xe713,0xe735,0xe909,0xe707,0xe708,0xe916,0xe8c7,0xe8c8,0xe8c9,0xe7bf,0xe753,0xe7c3,0xe73e,0xe8fb,0xe72e,0xe7ba,0xe7c9,0xe706,0xe9d2,0xe823,0xe81c,0xe825,0xe768,0xe839,0xe917,0xe709,0xe898,0xe896,0xe71d,0xe8b7,0xe70b,0xe716];
    Brush Rarity(int i)=>B((o.Light?new[]{"#485E71","#097551","#2060A1","#7443A8","#965600","#B92B46"}
        :new[]{"#C2D2DF","#69DEA6","#70B8FF","#BB9BFF","#FFBD61","#FF858C"})[i]);

    FrameworkElement Medal(Goal g)
    {
        var c=Rarity(g.Rarity);
        var tint=c.Clone();tint.Opacity=.12;
        var grid=new Grid{Width=54,Height=60,Margin=new(3,3,10,3)};
        grid.Children.Add(new System.Windows.Shapes.Path{
            Data=Geometry.Parse("M27 1 L52 15 L52 45 L27 59 L2 45 L2 15 Z"),
            Stroke=c,StrokeThickness=1.3,Fill=tint});
        var mark=Glyph(awardIcons[g.Id],c);
        mark.Width=32;mark.Margin=M(0);mark.TextAlignment=TextAlignment.Center;
        mark.FontSize=24;mark.FontFamily=new("Segoe MDL2 Assets");
        grid.Children.Add(mark);
        return grid;
    }

    static string ProgressOf(Goal g)
    {
        if(g.Id is 22 or 27)return TimeSpan.FromSeconds(g.Value).ToString(@"d\.hh\:mm\:ss")+" / "+(g.Target/3600).ToString("N0")+" ч";
        if(g.Target<=1)return Pct(Math.Clamp(100*g.Value/g.Target,0,100));
        string unit=g.Id switch
        {
            2 or 3 or 4 or 5 or 13 or 14 or 20 or 29 or 30=>" ГБ",
            10 or 11 or 12 or 24=>" ₽",
            16 or 15=>" %",
            23=>" ч",
            26=>" МБ",
            18 or 32=>" дн.",
            _=>""
        };
        return g.Value.ToString("0.##")+" / "+g.Target.ToString("0.##")+unit;
    }

    void Awards()
    {
        var goals=Goals().OrderBy(g=>state.Won.ContainsKey(g.Id)).ThenByDescending(g=>g.Value/g.Target).ToArray();
        var next=goals.FirstOrDefault(g=>!state.Won.ContainsKey(g.Id));
        string NameOf(Goal g)=>o.Humor?g.Name:"№ "+(g.Id+1);
        var last=goals.Where(g=>state.Won.ContainsKey(g.Id)).MaxBy(g=>state.Won[g.Id]);
        var left=Stack(Caption(L("Achievements")),
            Text(L("AwardProgress",state.Won.Count,goals.Length),24,Ink,true),
            Bar(()=>100d*state.Won.Count/goals.Length,colors[0]),
            Text(last==null?"—":L("AwardLast")+"  ·  "+NameOf(last),14,Muted));
        var right=next==null?Stack(Text("100 %",26,Accent,true)):
            Stack(Caption(L("AwardNext")),Row(Medal(next),Stack(Text(NameOf(next),19,Ink,true),Text(next.Detail,14,Muted))));
        Add(Pane(Pair(left,right,1,740),true));
        var filters=Line();
        string[] titles=[L("AwardAll"),L("AwardOpen"),L("AwardDone")];
        for(int i=0;i<titles.Length;i++)
        {
            int target=i;
            filters.Children.Add(Btn(titles[i],()=>{rewardFilter=target;CurrentPage.Scroll=0;Go(7);},i==rewardFilter));
        }
        Add(Ends(Text(L("AwardCollection"),19,Ink,true),filters));
        var cards=new List<UIElement>();
        var progress=new Dictionary<int,(ProgressBar bar,TextBlock text)>();
        foreach(var g in goals)
        {
            bool won=state.Won.TryGetValue(g.Id,out var date);
            if(rewardFilter==1 && won || rewardFilter==2 && !won)continue;
            var tone=Rarity(g.Rarity);
            var head=Row(Medal(g),Stack(Text(L("Rewards"+(257+g.Rarity)).ToUpper(),11,tone,true),
                Text(NameOf(g),17,Ink,true)));
            var description=Text(g.Detail,14,Muted);
            description.VerticalAlignment=VerticalAlignment.Top;
            var status=Stack();
            if(won) status.Children.Add(Ends(Text("✓  "+L("AwardDone"),13,Accent,true),Text(date.ToString("g"),13,Muted)));
            else
            {
                var bar=new ProgressBar{Maximum=100,Height=5,Foreground=tone,Style=(Style)FindResource("RtnProgress"),Margin=M(5)};
                var detail=Text("",13,tone,true);
                progress[g.Id]=(bar,detail);
                status.Children.Add(bar);
                status.Children.Add(detail);
            }
            var tile=Pane(Bottom(head,description,status));
            if(won)
            {
                var shade=tone.Clone();shade.Opacity=.25;
                tile.BorderBrush=shade;
            }
            cards.Add(tile);
        }
        if(cards.Count>0)Add(Tiles(340,7,cards.ToArray()));
        else Add(Text(L("AwardNone"),15,Muted));
        void Sync()
        {
            foreach(var g in Goals())
                if(progress.TryGetValue(g.Id,out var item))
                {
                    item.bar.Value=Math.Min(100,100*g.Value/g.Target);
                    item.text.Text=ProgressOf(g);
                }
        }
        Sync();updates.Add(Sync);
    }

    void Messages()
    {
        var controls=Stack(Text(L("Options"),18,Ink,true),Divider(),
            Flag(L("Rewards263"),o.Quiet,v=>o.Quiet=v),
            Flag(L("Rewards264"),o.Alerts,v=>o.Alerts=v),
            Flag(L("Rewards265"),o.Medals,v=>o.Medals=v),
            Flag(L("Rewards266"),o.Events,v=>o.Events=v),Divider(),
            Flag(L("Rewards267"),o.Sounds,v=>o.Sounds=v),
            Pick([L("Cash"),L("SystemSound")],o.SoundKind,i=>{o.SoundKind=i;o.Save();}),Text(L("Rewards268"),13,Muted));
        var feed=Stack();
        var search=Search(CurrentPage.Search,L("SearchEvents"));
        string? previous=null;
        void Sync(bool force)
        {
            if(!force && previous==state.History.FirstOrDefault())return;
            previous=state.History.FirstOrDefault();
            feed.Children.Clear();
            string day="";
            foreach(var message in state.History)
            {
                var pieces=message.Split("   ·   ",2);
                bool medal=message.Contains(L("Rewards256")) || message.Contains(L("Rewards190"));
                if(journalFilter==1 && !medal || journalFilter==2 && medal ||
                    !message.Contains(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase))continue;
                bool parsed=DateTime.TryParse(pieces[0],out var date);
                string heading=parsed?date.ToString("d MMMM yyyy"):"—";
                if(day!=heading){day=heading;feed.Children.Add(Caption(day));}
                var item=Text(pieces.Last(),14,Ink,medal);
                var time=Text(parsed?date.ToString("HH:mm"):"",13,Muted);
                time.Width=48;
                feed.Children.Add(Row(time,Row(Emblem(medal?0xe734:0xe9d9,medal?Tone(1):Accent,28),item)));
                feed.Children.Add(Divider());
            }
            if(feed.Children.Count==0)feed.Children.Add(Text(L(state.History.Count==0?"EmptyHistory":"NoEvents"),14,Muted));
        }
        search.TextChanged+=(_,_)=>Sync(true);
        var picker=Pick([L("JournalAll"),L("JournalMedals"),L("JournalOther")],journalFilter,i=>{journalFilter=i;Sync(true);});
        Sync(true);updates.Add(()=>Sync(false));
        var journal=Pane(Bottom(Stack(Text(L("Alerts"),18,Ink,true),Line(search,picker),Divider()),
            new ScrollViewer{Content=feed,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}));
        var options=Pane(controls);
        options.VerticalAlignment=VerticalAlignment.Top;
        body.MinimumForWidth=w=>w<930?1060:550;
        Fill(Pair(journal,options,1.45,930),550,1350);
    }
}

