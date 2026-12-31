namespace RTN;

partial class Shell
{
    (int kind, string key)? entity;
    readonly Stack<(int page, (int kind, string key)? item, double scroll)> trail = new();
    int calendarUnit=2;
    DateTime calendarDate=DateTime.Today;
    int grain;
    DateTime monthShown = DateTime.Today.AddDays(1 - DateTime.Today.Day);
    DateTime compareStart = DateTime.Today.AddDays(-1), compareEnd = DateTime.Today.AddDays(-1);

    void RememberPage()
    {
        if(trail.Count==64)
        {
            var recent=trail.Take(48).Reverse().ToArray();
            trail.Clear();
            foreach(var entry in recent)trail.Push(entry);
        }
        trail.Push((page,entity,(body.Parent as ScrollViewer)?.VerticalOffset??CurrentPage.Scroll));
    }

    void OpenEntity(int kind, string key)
    {
        RememberPage();
        entity=(kind,key);
        Go(kind,false);
    }

    bool Back()
    {
        if(page==6 && indexTrail.TryPop(out var previous))
        {
            (vm.Period,vm.From,vm.To,indexUnit)=previous;
            Go(6,false);
            return true;
        }
        if(!trail.TryPop(out var back))return false;
        entity=back.item;
        states[back.page].Scroll=back.scroll;
        Go(back.page,false);
        return true;
    }
    void BackToList()=>Back();

    void SetCalendar(DateTime date,int unit)
    {
        calendarDate=date.Date;
        calendarUnit=unit;
        monthShown=CalendarStats.Floor(date,3);
        vm.CalendarStart=CalendarStats.Floor(date,unit);
        vm.CalendarEnd=CalendarStats.Next(vm.CalendarStart,unit).AddDays(-1);
        compareStart=CalendarStats.Next(vm.CalendarStart,unit,-1);
        compareEnd=vm.CalendarStart.AddDays(-1);
    }

    void OpenCalendar(DateTime date,int unit)
    {
        SetCalendar(date,unit);
        Go(12);
    }

    UIElement Trend(Row[] data, Action refresh)
    {
        var periods = data.GroupBy(row => grain switch
        {
            0 => row.At.Date.AddHours(row.At.Hour),
            1 => row.At.Date,
            _ => new DateTime(row.At.Year, row.At.Month, 1)
        }).OrderBy(g => g.Key).ToArray();
        var header = Ends(Text("Объём трафика · МБ", 17, Ink, true), Pick(["По часам", "По дням", "По месяцам"], grain, i => { grain = i; refresh(); }));
        if (periods.Length == 0) return Card(header, Text(L("Charts28"), 14, Muted));
        var peak = periods.MaxBy(g => g.SumV().Total)!;
        string format = grain switch { 0 => "dd.MM HH:mm", 1 => "dd.MM.yy", _ => "MM.yyyy" };
        var groups = periods.TakeLast(360).ToArray();
        return Card(header, Plot(["МБ"], [groups.Select(g => g.SumV().Total / 1e6).ToArray()], 210, groups.Select(g => g.Key.ToString(format)).ToArray()),
            Text("Рекорд за период   ·   " + peak.Key.ToString(format) + "   ·   " + vm.Size(peak.SumV().Total)
                + (periods.Length > 360 ? "   /   Показаны последние 360 интервалов" : ""), 14, Accent, true));
    }

    void EntityPage()
    {
        var (kind, key) = entity!.Value;
        var title = kind switch { 1 => AppName(key), 2 => Country(key), _ => key == "" ? L("SiteUnknown") : key };
        Add(Text(title,21,Accent,true));
        var content = Stack();
        Add(content);
        if(o.Level>=2 && kind==11 && o.Jokes.Sites)Add(Text("Сатира · "+Lexicon.Service(key),15,Accent,true));
        if (kind == 11)
        {
            var graph = Plot([o.Bits ? "Мбит/с" : "МБ/с"], [new double[60]], 175);
            if(vm.IncludesNow)Add(Card(Text("Последняя минута", 17, Ink, true), graph, Text(SitePrivacy, 13, Muted)));
            SiteMeter.Item? current = null;
            void UpdateSite()
            {
                if(vm.IncludesNow)graph.Set([engine.SiteSeries(key).Select(x => vm.Scale((long)x)).ToArray()]);
                var site = periodSites.FirstOrDefault(x => x.Name == key);
                if (site != null && site == current && content.Children.Count > 0) return;
                current = site;
                content.Children.Clear();
                if (site == null) { content.Children.Add(Text(siteBusy?"Загрузка…":"Нет данных за период")); return; }
                content.Children.Add(Pane(Stack(Caption(SitePeriod), Text(vm.Size(site.Total.Total), 28, Ink, true),
                    Text("↓ " + vm.Size(site.Total.Down) + "     ↑ " + vm.Size(site.Total.Up)),
                    Text("CDN   ·   " + (site.Cdn == "" ? "—" : site.Cdn), 16, Muted)), true));
                content.Children.Add(Tiles(260, 3, Card(Text("Пик"), Text(vm.SpeedText(site.Peak), 20, Accent, true)),
                    Card(Text("Средняя"), Text(site.Average<0?"—":vm.SpeedText(site.Average), 20, Ink, true)),
                    Card(Text("Сейчас"), Text(vm.IncludesNow?vm.SpeedText(site.Speed.Total):"—", 20, Ink, true))));

            }
            ActivityPanel();
            UpdateSite(); updates.Add(UpdateSite); return;
        }

        long version = -1;
        int firstUpdate = updates.Count;
        var links = Stack();
        var chart = Stack();
        int limit = 15;
        Row[] rows = [];
        Volume amount = default;
        string Peak() => vm.EntityPeak(key) is double p ? p.ToString("N3") + (o.Bits ? L("Dashboard67") : L("Dashboard68")) : "—";
        string Average() => vm.S.Active(vm.Begin, vm.Until) is long seconds && seconds > 0 ? vm.SpeedText(amount.Total / seconds) : "—";
        Add(Tiles(245, 3, Metric("За период", 0xe774, () => vm.Size(amount.Total), Accent),
            Metric("Пик", 0xe9d9, Peak, Tone(1)), Metric("Средняя", 0xe9d2, Average, Tone(3))),
            Live(() => "↓ " + vm.Size(amount.Down) + "      ↑ " + vm.Size(amount.Up) + "      ·      Средняя за время наблюдения. Пики учитываются с 0.12.0.", 14, Muted),
            chart, links);
        void Draw() { chart.Children.Clear(); chart.Children.Add(Trend(rows, Draw)); }
        void Refresh()
        {
            if (vm.Loading || version == vm.Version) return;
            version = vm.Version;
            rows = vm.Web.Where(r => (kind == 1 ? r.K.App : r.K.Country) == key).ToArray();
            amount = rows.SumV();
            content.Children.Clear();
            if(o.Level>=2 && kind==1 && o.Jokes.Apps)
            {
                var abroad=rows.Where(x=>x.Cat==1).SumV();
                var ru=rows.Where(x=>x.Cat==0).SumV();
                var dossier=Assessment.Describe(key,amount,abroad,ru.Total,
                    rows.Where(x=>x.Cat<2).Select(x=>x.K.Country).Distinct().Count(),
                    rows.Where(x=>x.At.Hour<6).SumV().Total,vm.Peaks.GetValueOrDefault(key),o,"—");
                content.Children.Add(Card(Caption("Сатира · материалы дела"),Text(dossier.Explanation,14,Ink)));
            }
            if(o.Level>=2 && kind==2 && o.Jokes.Countries)
                content.Children.Add(Text("Сатира · "+Lexicon.CountryStatus(key,amount,vm.Total.Total),15,Accent,true));
            Draw();
            links.Children.Clear();
            links.Children.Add(Caption(kind == 1 ? "Связанные страны" : "Связанные приложения"));
            var groups = rows.GroupBy(x => kind == 1 ? x.K.Country : x.K.App).OrderByDescending(g => g.SumV().Total).ToArray();
            var items = groups.Take(limit).Select(g =>
            {
                var b = Btn("", () => OpenEntity(kind == 1 ? 2 : 1, g.Key));
                b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                b.Content = Ends(Text(kind == 1 ? Country(g.Key) : AppName(g.Key)), Text(vm.Size(g.SumV().Total) + "   ›", 14, Accent, true));
                return (UIElement)b;
            }).ToArray();
            if (items.Length > 0) links.Children.Add(Tiles(320, 3, items));
            if (limit < groups.Length) links.Children.Add(Btn("Показать ещё", () => { limit += 30; version = -1; Refresh(); }));
        }
        Refresh(); updates.Insert(firstUpdate, Refresh);
    }

    void HistoryPage()
    {
        var calendar = Stack();
        var summary = Stack();
        var trend = Stack();
        var heat = Stack();
        var previous = Stack();
        var start = new DatePicker { SelectedDate = compareStart, Margin = M(5) };
        var end = new DatePicker { SelectedDate = compareEnd, Margin = M(5) };
        var reader = new HistoryReader();
        CurrentPage.Cleanup.Add(reader.Dispose);
        var compare = Btn("Сравнить", () =>
        {
            if (start.SelectedDate is not DateTime a || end.SelectedDate is not DateTime b || b < a || b == DateTime.MaxValue.Date)
            { MessageBox.Show(this, "Проверьте границы периода"); return; }
            compareStart = a; compareEnd = b; reader.Dispose(); Compare();
        }, true);
        Add(Pair(Card(Line(Pick([L("DayMode"),L("WeekMode"),L("MonthMode")],calendarUnit-1,i=>OpenCalendar(calendarDate,i+1)),Btn("‹", () => Move(-1)), Btn("Сегодня", () => { OpenCalendar(DateTime.Today,calendarUnit); }),
            Btn("›", () => Move(1))), calendar), Stack(summary, Card(Text("Сравнить с периодом", 17, Ink, true), Line(start, end, compare,Btn("Предыдущий период",()=>{
                compareStart=CalendarStats.Next(vm.CalendarStart,calendarUnit,-1);compareEnd=vm.CalendarStart.AddDays(-1);
                start.SelectedDate=compareStart;end.SelectedDate=compareEnd;reader.Dispose();Compare();
            })), previous)), 1, 950), trend, heat);
        void Move(int step)
        {
            if (monthShown.Year == 1 && step < 0 || monthShown.Year == 9999 && step > 0) return;
            monthShown = monthShown.AddMonths(step); DrawMonth();
        }
        bool comparing=false;
        void Compare()
        {
            long a = Unix(compareStart), b = Unix(compareEnd.AddDays(1));
            if (!engine.TryWindow(out var window)) return;
            var result = reader.Read(new Request(a, Math.Min(b, window.Cut), Slice.Pairs, 0, 0, 0, 0, 0));
            comparing=result==null;
            previous.Children.Clear();
            if (result == null) { previous.Children.Add(Text(reader.Error == "" ? L("WaitingForData") : reader.Error)); return; }
            var other = result.Rows.Web().SumV() + window.Rows.Web().Between(a, b).SumV();
            if((other.Total==0 && vm.S.Active(a,b)==0) || (vm.Total.Total==0 && vm.S.Active(vm.Begin,vm.Until)==0))
            {
                previous.Children.Add(Text("Сравнение недоступно · нет наблюдений за один из периодов",14,Muted));return;
            }
            long delta = vm.Total.Total - other.Total;
            string diff = other.Total > 0 ? ((double)delta / other.Total).ToString("+0.0%;-0.0%;0%") : "—";
            previous.Children.Add(Text($"Сравниваемый объём   {vm.Size(other.Total)}", 15, Ink, true));
            previous.Children.Add(Text("Разница   " + (delta < 0 ? "−" : "+") + vm.Size(Math.Abs(delta)) + "   ·   " + diff, 16, Accent, true));
            previous.Children.Add(Text("Зафиксировано наблюдений: " + TimeSpan.FromSeconds(vm.S.Active(a, b)).ToString("g"), 13, Muted));
        }
        void DrawMonth()
        {
            calendar.Children.Clear();
            calendar.Children.Add(Text(monthShown.ToString("MMMM yyyy"), 19, Ink, true));
            var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 7 };
            foreach (var name in new[] { "Пн", "Вт", "Ср", "Чт", "Пт", "Сб", "Вс" }) grid.Children.Add(Text(name, 13, Muted));
            var first=CalendarStats.Monday(monthShown);
            var limit=CalendarStats.Monday(monthShown.AddMonths(1).AddDays(-1)).AddDays(7);
            var dates=vm.S.Totals.Past.Where(x=>x.Key>=first && x.Key<limit).ToDictionary(x=>x.Key,x=>x.Value.Web.Total);
            var today=Local(vm.S.Time).Date;
            if(today>=first && today<limit)dates[today]=vm.S.Totals.Today.Web.Total;
            var seen=vm.S.Observed(Unix(first),Unix(limit)).Keys.Select(x=>Local(x).Date).ToHashSet();
            long max=dates.Values.DefaultIfEmpty().Max();
            for(var current=first;current<limit;current=current.AddDays(1))
            {
                var d=current;
                long n = dates.GetValueOrDefault(d);
                var b = Btn(d.Month==monthShown.Month?d.Day.ToString():d.ToString("dd.MM"), ()=>OpenCalendar(d,calendarUnit));
                if(d.Month!=monthShown.Month)b.Foreground=Muted;
                b.Padding = M(2); b.Margin = M(2); b.Height = 42;
                b.IsEnabled = d <= DateTime.Today;
                b.ToolTip = d.ToString("d") + "   ·   " + (n==0 && !seen.Contains(d)?"Нет наблюдений":vm.Size(n));
                if (n > 0) { var shade = Accent.Clone(); shade.Opacity = .16 + .72 * Math.Sqrt((double)n / max); b.Background = shade; if (shade.Opacity > .55) b.Foreground = OnAccent; }
                if (d>=vm.CalendarStart && d<=vm.CalendarEnd){b.BorderBrush=Accent;b.BorderThickness=M(2);}
                grid.Children.Add(b);
            }
            calendar.Children.Add(grid);
            calendar.Children.Add(Text("Яркость — объём за день. Рамка — выбранный период.", 13, Muted));
        }
        var cancellation=new CancellationTokenSource();
        CurrentPage.Cleanup.Add(()=>{cancellation.Cancel();cancellation.Dispose();});
        var token=cancellation.Token;
        var siteLabel=Text("",14,Ink);
        long minute=-1;
        bool busy=false;
        void Show(CalendarStats.Summary stats,long from,long until,long now)
        {
            long span=Math.Max(0,Math.Min(until,now)-from);
            var observations=vm.S.Observed(from,until);
            var covered=observations.Keys.Select(x=>CalendarStats.Floor(Local(x),0)).ToHashSet();
            var activeDays=covered.Select(x=>x.Date).ToHashSet();
            long observed=Math.Min(span,observations.Values.Sum());
            var peak=stats.Hours.DefaultIfEmpty().MaxBy(x=>x.Value);
            if(siteLabel.Parent is Panel parent)parent.Children.Remove(siteLabel);
            string app=stats.App==""?"—":AppName(stats.App);
            string country=stats.Country==""?"—":Country(stats.Country);
            var card=Stack(Caption(L("CalendarRange",vm.CalendarStart,vm.CalendarEnd)),Text(observed==0 && vm.Total.Total==0?"Нет наблюдений":vm.Size(vm.Total.Total),26,Accent,true),
                Text(stats.Hours.Count>0?$"Пик   {peak.Key:dd.MM HH}:00   ·   {vm.Size(peak.Value)}":"Нет зафиксированного трафика"),
                Text("Приложение   "+app+(stats.App==""?"":" · "+vm.Size(stats.AppBytes))),siteLabel,
                Text("Страна   "+country+(stats.Country==""?"":" · "+vm.Size(stats.CountryBytes))),
                Text($"Наблюдение   {TimeSpan.FromSeconds(observed):g}   ·   Пропуски   {TimeSpan.FromSeconds(span-observed):g}",13,Muted),
                Text($"Распознано по объёму   ·   страны {Pct(Stats.Share(stats.Located,vm.Total.Total))}   ·   приложения {Pct(Stats.Share(vm.Total.Total-stats.Unknown,vm.Total.Total))}",13,Muted));
            if(o.Level>0 && stats.Hours.Count>0)
                card.Children.Add(Text(o.Level switch {
                    1=>$"Самый прожорливый час начался в {peak.Key:HH}:00.",
                    2 when peak.Key.Hour<6=>$"В {peak.Key:HH}:00 ведомство спало. Канал работал сверхурочно.",
                    3 when stats.App!=""=>$"{app} вызвано на комиссию. Объяснение «само обновилось» уже подшито к делу.",
                    _=>$"В {peak.Key:HH}:00 освоено {vm.Size(peak.Value)}. План по освоению канала перевыполнен."
                },14,Accent));
            summary.Children.Clear();summary.Children.Add(Pane(card,true));
            trend.Children.Clear();heat.Children.Clear();
            int count=calendarUnit==1?24:(vm.CalendarEnd-vm.CalendarStart).Days+1;
            var dates=Enumerable.Range(0,count).Select(i=>calendarUnit==1?vm.CalendarStart.AddHours(i):vm.CalendarStart.AddDays(i)).ToArray();
            var sums=stats.Hours.GroupBy(x=>calendarUnit==1?x.Key:x.Key.Date).ToDictionary(g=>g.Key,g=>g.Sum(x=>x.Value));
            double Value(DateTime d)
            {
                if(sums.TryGetValue(d,out long n))return n/1e6;
                return (calendarUnit==1?covered.Contains(d):activeDays.Contains(d))?0:double.NaN;
            }
            var plot=Plot(["МБ"],[dates.Select(Value).ToArray()],210,dates.Select(d=>d.ToString(calendarUnit==1?"HH:mm":"ddd dd.MM")).ToArray());
            if(calendarUnit!=1)plot.SelectPoint=i=>OpenCalendar(dates[i],1);
            trend.Children.Add(Card(Text(calendarUnit==1?"По часам · МБ":"По дням · МБ   /   Нажмите точку для детализации",17,Ink,true),plot,
                Text("Разрыв — нет наблюдений. Ноль — наблюдение без трафика.",13,Muted)));
            if(calendarUnit!=1)
            {
                var cells=new System.Windows.Controls.Primitives.UniformGrid{Columns=25,MinWidth=860};
                cells.Children.Add(new Border());
                for(int h=0;h<24;h++)cells.Children.Add(Text(h.ToString("00"),11,Muted));
                long max=Math.Max(1,stats.Hours.Values.DefaultIfEmpty().Max());
                foreach(var date in dates)
                {
                    cells.Children.Add(Text(date.ToString("dd ddd"),11,Muted));
                    for(int h=0;h<24;h++)
                    {
                        var hour=date.AddHours(h);
                        long v=stats.Hours.GetValueOrDefault(hour);
                        bool seen=v>0 || covered.Contains(hour);
                        var color=Accent.Clone();color.Opacity=.08+.92*Math.Sqrt((double)v/max);
                        var cell=new Border{Background=seen?color:Brushes.Transparent,BorderBrush=Rule,BorderThickness=M(1),
                            Margin=M(1),Height=calendarUnit==2?24:15,CornerRadius=new(3),Cursor=System.Windows.Input.Cursors.Hand,
                            ToolTip=$"{hour:dd.MM HH}:00 · "+(seen?vm.Size(v):"Нет наблюдений")};
                        cell.MouseLeftButtonUp+=(_,_)=>{if(date<=DateTime.Today)OpenCalendar(date,1);};
                        cells.Children.Add(cell);
                    }
                }
                heat.Children.Add(Card(Text("Трафик по датам и часам",17,Ink,true),
                    new ScrollViewer{Content=cells,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled}));
            }
            var gaps=Observation.Gaps(observations,from,Math.Min(until,now));
            var missing=Stack();
            foreach(var (a,b) in gaps.TakeLast(25).Reverse())missing.Children.Add(Text($"{Local(a):dd.MM HH:mm} — {Local(b):dd.MM HH:mm}"));
            heat.Children.Add(new Expander{Header=$"Пропущенные интервалы · {gaps.Count} (последние 25)",Content=missing});
        }
        async void Sync()
        {
            if(vm.Loading || busy || token.IsCancellationRequested)return;
            if(previous.Children.Count==0 || comparing || minute!=vm.S.Time/60 && vm.IncludesNow)Compare();
            var leader=periodSites.Where(x=>x.Name!="").MaxBy(x=>x.Total.Total);
            long span=Math.Max(0,Math.Min(vm.Until,vm.S.Time)-vm.Begin);
            string coverage=siteSeconds<=0||span==0?"покрытие неизвестно":siteSeconds/span<.001?"покрытие < 0,1 %":$"покрытие {Math.Min(1,siteSeconds/span):P1}";
            siteLabel.Text=siteBusy && leader==null?"Сайты · загрузка…":leader==null?"Сайты · нет распознанных данных"+SiteStatus:
                $"Сайт среди распознанных   {leader.Name} · {vm.Size(leader.Total.Total)}   /   {coverage}{SiteStatus}";
            long tick=vm.IncludesNow?vm.S.Time/60:0;
            if(minute==tick)return;
            busy=true;
            try
            {
                long from=vm.Begin,until=vm.Until,now=vm.S.Time;
                var rows=vm.Web;
                var key=("calendar",from,until,tick,engine.CacheGeneration,vm.S.Revision);
                var cache=vm.history.Cache;
                var stats=cache.Lookup<CalendarStats.Summary>(key);
                if(stats==null)
                {
                    stats=await Task.Run(()=>CalendarStats.Calculate(rows,token),token);
                    if(token.IsCancellationRequested)return;
                    cache.Put(key,stats,1024+stats.Hours.Count*64L);
                }
                minute=tick;
                Safe(()=>{DrawMonth();Show(stats,from,until,now);});
            }
            catch(OperationCanceledException) when(token.IsCancellationRequested){}
            finally{busy=false;}
        }
        DrawMonth();Sync();updates.Add(Sync);
    }
}
