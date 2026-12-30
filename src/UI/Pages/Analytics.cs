namespace RTN;

partial class Shell
{
    (int kind, string key)? entity;
    readonly Stack<(int page, (int kind, string key)? item, double scroll)> trail = new();
    bool analytics;
    int grain;
    DateTime monthShown = DateTime.Today.AddDays(1 - DateTime.Today.Day);
    DateTime compareStart = DateTime.Today.AddDays(-1), compareEnd = DateTime.Today.AddDays(-1);

    void OpenEntity(int kind, string key)
    {
        trail.Push((page, entity, (body.Parent as ScrollViewer)?.VerticalOffset ?? CurrentPage.Scroll));
        entity = (kind, key);
        Go(kind);
    }

    void BackToList()
    {
        var back = trail.Pop();
        entity = back.item;
        Go(back.page);
        CurrentPage.Scroll = back.scroll;
    }

    UIElement AnalysisControls() => Line(Btn("Календарь и сравнение  →", () =>
    {
        analytics = true;
        monthShown = Local(Math.Min(vm.Until - 1, vm.S.Time)).Date;
        monthShown = monthShown.AddDays(1 - monthShown.Day);
        Go(4);
    }, true), Text("Рекорды, активность и пропуски наблюдения", 13, Muted));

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
        Add(Line(Btn("‹  Назад", BackToList), Text(title, 21, Accent, true)));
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
        Add(Line(Btn("‹  Таблица", () => { analytics = false; Go(4); }), Text("Основной период выбирается вверху", 13, Muted)));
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
        Add(Pair(Card(Line(Btn("‹", () => Move(-1)), Btn("Сегодня", () => { monthShown = new(DateTime.Today.Year, DateTime.Today.Month, 1); DrawMonth(); }),
            Btn("›", () => Move(1))), calendar), Stack(summary, Card(Text("Сравнить с периодом", 17, Ink, true), Line(start, end, compare), previous)), 1, 950), trend, heat);
        void Move(int step)
        {
            if (monthShown.Year == 1 && step < 0 || monthShown.Year == 9999 && step > 0) return;
            monthShown = monthShown.AddMonths(step); DrawMonth();
        }
        void Compare()
        {
            long a = Unix(compareStart), b = Unix(compareEnd.AddDays(1));
            if (!engine.TryWindow(out var window)) return;
            var result = reader.Read(new Request(a, Math.Min(b, window.Cut), Slice.Pairs, 0, 0, 0, 0, 0));
            previous.Children.Clear();
            if (result == null) { previous.Children.Add(Text(reader.Error == "" ? L("WaitingForData") : reader.Error)); return; }
            var other = result.Rows.Web().SumV() + window.Rows.Web().Between(a, b).SumV();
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
            for (int i = 0; i < ((int)monthShown.DayOfWeek + 6) % 7; i++) grid.Children.Add(new Border());
            var dates = vm.S.Totals.Past.ToDictionary(x => x.Key, x => x.Value.Web.Total);
            dates[Local(vm.S.Time).Date] = vm.S.Totals.Today.Web.Total;
            long max = dates.Where(x => x.Key.Year == monthShown.Year && x.Key.Month == monthShown.Month).Select(x => x.Value).DefaultIfEmpty().Max();
            for (int i = 0; i < DateTime.DaysInMonth(monthShown.Year, monthShown.Month); i++)
            {
                var d = monthShown.AddDays(i);
                long n = dates.GetValueOrDefault(d);
                var b = Btn(d.Day.ToString(), () => { vm.From = vm.To = d; vm.Period = 8; grain = 0; Go(4); });
                b.Padding = M(2); b.Margin = M(2); b.Height = 42;
                b.IsEnabled = d <= DateTime.Today;
                b.ToolTip = d.ToString("d") + "   ·   " + vm.Size(n);
                if (n > 0) { var shade = Accent.Clone(); shade.Opacity = .16 + .72 * Math.Sqrt((double)n / max); b.Background = shade; if (shade.Opacity > .55) b.Foreground = OnAccent; }
                if (Unix(d) >= vm.Begin && Unix(d) < vm.Until) b.BorderBrush = Accent;
                grid.Children.Add(b);
            }
            calendar.Children.Add(grid);
            calendar.Children.Add(Text("Яркость показывает объём за день. Нажмите дату для почасового графика.", 13, Muted));
        }
        long version = -1;
        void Draw() { trend.Children.Clear(); trend.Children.Add(Trend(vm.Web, Draw)); }
        long lastMinute = -1;
        void Sync()
        {
            if (vm.Loading) return;
            Compare();
            if (version >= 0 && lastMinute == vm.S.Time / 60) return;
            lastMinute = vm.S.Time / 60;
            version = vm.Version;
            long from = vm.Begin == 0 ? vm.S.Totals.Past.Select(x => Unix(x.Key)).DefaultIfEmpty(Unix(DateTime.Today)).Min() : vm.Begin;
            DrawMonth(); Draw();
            heat.Children.Clear();
            var hours = vm.Web.GroupBy(x => (((int)x.At.DayOfWeek + 6) % 7, x.At.Hour)).ToDictionary(g => g.Key, g => g.SumV().Total);
            var cells = new System.Windows.Controls.Primitives.UniformGrid { Columns = 25, MinWidth = 740 };
            var names = new[] { "Пн", "Вт", "Ср", "Чт", "Пт", "Сб", "Вс" };
            cells.Children.Add(new Border());
            for (int h = 0; h < 24; h++) cells.Children.Add(Text(h.ToString("00"), 11, Muted));
            long max = hours.Values.DefaultIfEmpty().Max();
            for (int day = 0; day < 7; day++)
            {
                cells.Children.Add(Text(names[day], 12, Muted));
                for (int h = 0; h < 24; h++)
                {
                    long v = hours.GetValueOrDefault((day, h));
                    var color = Accent.Clone();
                    color.Opacity = v == 0 ? .04 : .13 + .87 * Math.Sqrt((double)v / max);
                    cells.Children.Add(new Border { Background = color, Margin = M(2), Height = 22, CornerRadius = new(4), ToolTip = $"{names[day]} {h:00}:00   ·   {vm.Size(v)}" });
                }
            }
            heat.Children.Add(Card(Text("Трафик по дням недели и часам", 17, Ink, true),
                new ScrollViewer { Content = cells, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled }));
            var gaps = Observation.Gaps(vm.S.Observed(from, vm.Until), from, Math.Min(vm.Until, vm.S.Time));
            var missing = Stack();
            foreach (var (a, b) in gaps.TakeLast(25).Reverse())
                missing.Children.Add(Text($"{Local(a):dd.MM.yyyy HH:mm}  —  {Local(b):dd.MM.yyyy HH:mm}    ·    {TimeSpan.FromSeconds(b - a):g}"));
            heat.Children.Add(new Expander { Margin = M(8), Header = $"Полностью пропущенные интервалы · {gaps.Count} (последние 25)", Content = missing });
            var known = vm.Amount[0].Total + vm.Amount[1].Total;

            long span = Math.Max(0, Math.Min(vm.Until, vm.S.Time) - from);
            long observed = Math.Min(span, vm.S.Active(from, vm.Until));
            var unknown = vm.Web.Where(r => r.K.App == "").SumV().Total;
            summary.Children.Clear();
            summary.Children.Add(Pane(Stack(Caption("Основной период"), Text(vm.Size(vm.Total.Total), 26, Accent, true),
                Text("Страна определена   " + Pct(vm.Total.Total == 0 ? null : Stats.Share(known, vm.Total.Total))),
                Text("Приложение определено   " + Pct(vm.Total.Total == 0 ? null : Stats.Share(vm.Total.Total - unknown, vm.Total.Total))),
                Text("Это доли распознанного объёма. Точность GeoIP неизвестна.", 13, Muted),
                Text("Наблюдение   " + Pct(span == 0 ? null : Stats.Share(observed, span)) + "   ·   Пропуски ≈ " + TimeSpan.FromSeconds(span - observed).ToString("g"), 14, Ink, true)), true));
        }
        Sync(); updates.Add(Sync);
    }
}
