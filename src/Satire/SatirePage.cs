namespace RTN;

partial class Shell
{
    int previewNumber;
    Border BureauStrip()
    {
        var office = notifications.Office;
        var mood = Lexicon.Lines("moods");
        var caption = Text("ЦИФРОВАЯ ДИКТАТУРА   /   " + mood[Lexicon.Mood(DateTime.Today) % mood.Length].ToUpper(), 11, Accent, true);
        var phrase = Text(o.Jokes.Self ? Lexicon.Privacy() : "Отчётность принята. Дело остаётся открытым.", 15, Ink, true);
        var more = Btn("Материалы дела  ›", () => { settingsTab = 5; Go(10); });
        var box = Pane(Ends(Stack(caption, phrase), more), true);
        box.Padding = new(12, 6, 12, 6);
        return box;
    }

    void SatireSettings()
    {
        var cfg = o.Jokes;
        var office = notifications.Office;
        string[] levels = ["Выключена", "Умеренная", "Полная", "Цифровая диктатура"];
        int[] intervals = [0, 60, 15, 5, 1];
        var example = Text(office.Preview(o, previewNumber), 16, Ink, true);
        void Change(int i) { o.Humor = i != 0; o.Satire = i; o.Save(); Go(10); }
        var mode = Pane(Stack(Caption("Режим ведомства"),
            Pick(levels, o.Level, Change),
            Text("Умеренная — заголовки и базовые статусы. Полная — профили и истории. Диктатура — баллы, редкие события и сводки.", 13, Muted),
            Divider(), Text("Пример · не событие", 13, Accent, true), example,
            Btn("Другая реплика", () => example.Text = office.Preview(o, ++previewNumber))), true);
        var switches = Card(Text("Где показывать шутки", 17, Ink, true), Divider(),
            Flag("Заголовки", cfg.Titles, v => cfg.Titles = v),
            Flag("Статусы приложений", cfg.Apps, v => cfg.Apps = v),
            Flag("Статусы стран", cfg.Countries, v => cfg.Countries = v),
            Flag("Сервисы и сайты", cfg.Sites, v => cfg.Sites = v),
            Flag("Самоирония РТН", cfg.Self, v => { cfg.Self = v; example.Text = office.Preview(o, previewNumber); }));
        var frequency = Card(Text("Сатирические уведомления", 17, Ink, true),
            Flag("События активности", o.Events, v => o.Events = v),
            Pick(["Только журнал", "Раз в час", "Раз в 15 минут", "Раз в 5 минут", "Бюрократический террор · раз в минуту"],
                Math.Max(0, Array.IndexOf(intervals, cfg.Interval)), i => { cfg.Interval = intervals[i]; o.Save(); }),
            Text("Это предел частоты. Баннер появляется только при подходящем событии. Награды и денежные пороги настраиваются отдельно.", 13, Muted));
        var strict = Card(Text("Цифровая диктатура", 17, Ink, true), Divider(),
            Flag("Игровая шкала подозрительности", cfg.Score, v => cfg.Score = v),
            Flag("Вымышленные ведомства", cfg.Agencies, v => cfg.Agencies = v),
            Flag("Редкие события", cfg.Secrets, v => cfg.Secrets = v),
            Flag("Ежедневные заключения", cfg.Daily, v => cfg.Daily = v),
            Text("Баллы от 0 до 100 рассчитываются от 10 МБ за выбранный период. Наведите на статус для разбора. Шкала не оценивает безопасность программы.", 13, Muted));
        Add(Pair(Stack(mode, switches), Stack(frequency, strict)));
        var archive = Stack();
        int last = -1, days = -1;
        void Sync()
        {
            var s = office.State;
            if (last == s.Archive.Count && days == s.Reports.Count) return;
            last = s.Archive.Count; days = s.Reports.Count;
            archive.Children.Clear();
            if ((Lexicon.Error ?? office.Error) is string error) archive.Children.Add(Text(error, 14, Tone(1)));
            archive.Children.Add(Ends(Text("Архив секретных материалов", 20, Ink, true), Text($"{last} / {Bureau.SecretCount}", 20, Accent, true)));
            var reports = new Expander { Header = $"Ежедневные заключения · {days}", Margin = M(5) };
            var list = Stack();
            if (days == 0) list.Children.Add(Text("Первая сводка появится после смены дня наблюдения в режиме диктатуры.", 13, Muted));
            foreach (string item in s.Reports) list.Children.Add(Card(Text(item)));
            reports.Content = list;
            archive.Children.Add(reports);
            if (last == 0) archive.Children.Add(Text("Пока всё тихо. Обстоятельства откроются вместе с находкой.", 14, Muted));
            else archive.Children.Add(Tiles(330, 3, s.Archive.Values.OrderByDescending(x => x.When).Select(x => (UIElement)Card(
                Text(Bureau.Ranks[x.Rarity] + "  ·  " + x.When.ToString("g"), 13, Rarity(x.Rarity), true),
                Text(x.Title, 17, Ink, true), Text(x.Message), Text(x.Evidence, 13, Muted))).ToArray()));
        }
        Sync(); updates.Add(Sync); Add(archive);
    }
}
