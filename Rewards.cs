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

    void Awards()
    {
        var grid = new System.Windows.Controls.Primitives.UniformGrid
        {
            Columns = 2
        };
        foreach (var g in Goals().OrderByDescending(g=>state.Won.ContainsKey(g.Id)).ThenByDescending(g=>g.Value/g.Target))
        {
            bool won = state.Won.TryGetValue(g.Id, out var date);
            var icon = Text(char.ConvertFromUtf32(new[] { 0xe701, 0xe774, 0xe80f, 0xe713, 0xe735, 0xe909, 0xe707, 0xe708, 0xe916, 0xe8c7, 0xe8c8, 0xe8c9, 0xe7bf, 0xe753, 0xe7c3, 0xe73e, 0xe8fb, 0xe72e, 0xe7ba, 0xe7c9, 0xe706, 0xe9d2, 0xe823, 0xe81c, 0xe825, 0xe768, 0xe839, 0xe917, 0xe708 + 1, 0xe898, 0xe896, 0xe71d, 0xe8b7, 0xe706 + 5, 0xe716 }[g.Id]), 26, won ? Accent : Muted);
            icon.FontFamily = new("Segoe MDL2 Assets");
            var card = Card(Line(icon, Text(o.Humor ? g.Name : "№ " + (g.Id + 1), 16, Ink, true)), Text(g.Detail), Bar(() => won ? 100 : 100 * g.Value / g.Target, colors[0]), Text(new[] { L("Rewards257"), L("Rewards258"), L("Rewards259"), L("Rewards260"), L("Rewards261"), L("Rewards262") }[g.Rarity] + "  ·  " + (won ? date.ToString("g") : Pct(100 * g.Value / g.Target)), 12, Muted));
            card.Background=won?PanelBrush:Brushes.Transparent;
            card.BorderThickness=new Thickness(0,0,0,1);
            card.CornerRadius=new CornerRadius(0);
            if(won)Fade(card);
            grid.Children.Add(card);
        }

        Add(Ends(Text(L("Achievements"),17,Ink,true),Text($"{state.Won.Count} / 35",23,Accent,true)),
            Bar(()=>100d*state.Won.Count/35,colors[0]),grid);
    }

    void Messages()
    {
        Add(Split(Card(Text(L("Options"),17,Ink,true),Divider(),Flag(L("Rewards263"), o.Quiet, v => o.Quiet = v), Flag(L("Rewards264"), o.Alerts, v => o.Alerts = v), Flag(L("Rewards265"), o.Medals, v => o.Medals = v), Flag(L("Rewards266"), o.Events, v => o.Events = v), Flag(L("Rewards267"), o.Sounds, v => o.Sounds = v), Pick([L("Cash"),L("SystemSound")],o.SoundKind,i=>{o.SoundKind=i;o.Save();}),Text(L("Rewards268"), 13, Muted)), Card(Text(L("Alerts"),17,Ink,true),Divider(),Live(() => string.Join("\n\n", state.History.DefaultIfEmpty(L("Rewards269"))))),.85));
    }
}

