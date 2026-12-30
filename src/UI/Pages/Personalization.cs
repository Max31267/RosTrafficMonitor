namespace RTN;
partial class Shell
{
    long nextThemeCheck;
    static bool WindowsLight()=>Microsoft.Win32.Registry.GetValue(
        @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
        "AppsUseLightTheme",0) is int n && n!=0;

    string Category(SiteMeter.Item site)=>o.Groups.GetValueOrDefault("site:"+site.Name,site.Name switch
    {
        "YouTube" or "Twitch" => "▶ Видео",
        "Steam" => "◆ Игры",
        "Discord" or "VK" or "Telegram" => "✉ Общение",
        "Яндекс" or "Google" => "⌕ Поиск",
        "GitHub" => "⚙ Разработка",
        "" => "—",
        _ =>site.Cdn==""?"◎ Веб":"☁ CDN"
    });

    void Personalize()
    {
        void Redraw(){o.Save();Theme();Go(10);}
        string[] labels=["Сводка","График и тариф","Распределение","Страны, приложения и сайты","Другие показатели"];
        var order=Stack(Text("Обзор",18,Ink,true),Text("Стрелки меняют порядок блоков",13,Muted));
        foreach(var id in o.Blocks)
        {
            void Move(int delta)
            {
                int pos=o.Blocks.IndexOf(id);
                int target=pos+delta;
                if(target<0 || target>=labels.Length)return;
                (o.Blocks[pos],o.Blocks[target])=(o.Blocks[target],o.Blocks[pos]);
                o.Save();Go(10);
            }
            order.Children.Add(Ends(Flag(labels[id],!o.Hidden.Contains(id),v=>{
                if(v)o.Hidden.Remove(id);
                else if(o.Hidden.Count<4)o.Hidden.Add(id);
                else Go(10);
            }),Line(Btn("↑",()=>Move(-1)),Btn("↓",()=>Move(1)))));
        }
        TextBox Input(string hint)=>new(){ToolTip=hint,Width=190,Foreground=Ink,Background=Surface,Margin=M(4)};
        var name=Input("Название профиля");
        var accent=Input("Цвет #RRGGBB");
        accent.Text=o.Highlight;
        var looks=Stack(Text("Оформление",18,Ink,true),Flag("Следовать теме Windows",o.WindowsTheme,v=>{o.WindowsTheme=v;Redraw();}),
            Line(Btn("Океан",()=>{o.Highlight="#399CDA";Redraw();}),Btn("Сирень",()=>{o.Highlight="#AB83E4";Redraw();}),
                Btn("Стандарт",()=>{o.Highlight="";Redraw();})),
            Line(Text("Акцент #RRGGBB"),accent,Btn("Применить",()=>{
                if(!System.Text.RegularExpressions.Regex.IsMatch(accent.Text,"^#[a-fA-F0-9]{6}$")){MessageBox.Show("Пример цвета — #63E4BC");return;}
                o.Highlight=accent.Text;Redraw();
            })));
        Look SnapshotLook()=>new(o.Light,o.WindowsTheme,o.Highlight,o.Blocks.ToArray(),o.Hidden.ToArray(),o.Compact);
        void Apply(Look profile)
        {
            if(profile.Order==null || profile.Hidden==null || profile.Color==null ||
               !profile.Order.Order().SequenceEqual(Enumerable.Range(0,5)) ||
               profile.Hidden.Any(x=>x<0||x>4) || profile.Hidden.Distinct().Count()>=5 ||
               profile.Color!=""&&!System.Text.RegularExpressions.Regex.IsMatch(profile.Color,"^#[a-fA-F0-9]{6}$"))
                throw new InvalidDataException("Проверьте профиль оформления");
            o.Light=profile.Light;o.WindowsTheme=profile.Windows;o.Highlight=profile.Color;
            o.Blocks=[..profile.Order];o.Hidden=[..profile.Hidden];o.Compact=profile.Compact;
            Redraw();
        }
        looks.Children.Add(Line(Text("Профиль"),name,Btn("Сохранить",()=>{
            if(name.Text.Trim() is {Length:>0 and <=48} key){o.Looks[key]=SnapshotLook();Redraw();}
        })));
        looks.Children.Add(Line(Btn("Экспорт оформления",()=>{
            var dlg=new Microsoft.Win32.SaveFileDialog{Filter="JSON|*.json",FileName="RTN-theme"};
            if(dlg.ShowDialog()==true)File.WriteAllText(dlg.FileName,JsonSerializer.Serialize(SnapshotLook()));
        }),Btn("Импорт оформления",()=>{
            var dlg=new Microsoft.Win32.OpenFileDialog{Filter="JSON|*.json"};
            if(dlg.ShowDialog()==true && new FileInfo(dlg.FileName).Length<65536)
                Apply(JsonSerializer.Deserialize<Look>(File.ReadAllText(dlg.FileName))??throw new InvalidDataException());
        })));
        foreach(var (key,look) in o.Looks)
            looks.Children.Add(Line(Btn(key,()=>Apply(look)),Btn("Удалить",()=>{o.Looks.Remove(key);Redraw();})));
        var entityName=Input("Например, Steam или steam.exe");
        var group=Input("Моя группа");
        int kind=0;
        var groups=Stack(Text("Свои группы",18,Ink,true),
            Text("Имена из таблиц вводятся вручную и сохраняются в настройках. По названию группы можно искать.",13,Muted),
            Line(Pick(["Приложение","Сайт"],0,i=>kind=i),Text("Имя"),entityName,Text("Группа"),group,Btn("Записать",()=>{
                if(entityName.Text.Trim() is {Length:>0 and <=253} value && group.Text.Trim() is {Length:>0 and <=60} title)
                {
                    o.Groups[(kind==0?"app:":"site:")+value]=title;Redraw();
                }
            })));
        foreach(var (key,title) in o.Groups)
            groups.Children.Add(Line(Text(key[(key.IndexOf(':')+1)..]+"   ·   "+title),Btn("Удалить",()=>{o.Groups.Remove(key);Redraw();})));
        Add(Pair(Card(order),Card(looks),1,900),Card(groups));
    }
}
