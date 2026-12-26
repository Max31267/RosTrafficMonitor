using Microsoft.Win32;
namespace RTN;
partial class Shell{
 CheckBox Flag(string label,bool value,Action<bool> save){
 var check=new CheckBox{Content=label,IsChecked=value,Margin=M(7),Foreground=Ink};
 check.Click+=(_,_)=>Safe(()=>{save(check.IsChecked==true);o.Save();});return check;
 }
 StackPanel Field(string title,object value,Action<string> save){
 var box=new TextBox{Text=value.ToString()??"",MinWidth=118,Margin=M(4)};
 string before=box.Text;
 box.LostKeyboardFocus+=(_,_)=>{
 if(before==box.Text)return;
 try{save(box.Text.Trim());o.Save();before=box.Text;}
 catch{box.Text=before;MessageBox.Show("Проверьте значение поля «"+title+"»");}};
 return Stack(Text(title,12,Muted),box);
 }
 static decimal Number(string s,decimal min=0,decimal max=1_000_000_000){
 var v=decimal.Parse(s.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture);
 if(v<min||v>max)throw new FormatException();return v;}
 Border Driver()=>Card(Text("Для захвата пакетов установите Npcap",18),Text("Откройте официальный сайт, установите драйвер со стандартными параметрами и повторите поиск. При ограничении доступа в Npcap могут понадобиться права администратора."),Line(Btn("Сайт Npcap",()=>OpenUrl("https://npcap.com/#download"),true),Btn("Повторить поиск",engine.Restart)));
 Border Adapters(){
 var list=Stack(Text("Сетевые адаптеры",18,Ink,true),Text("Пустой выбор — автоматический режим. Физические интерфейсы приоритетнее виртуальных, чтобы не считать туннель дважды.",13,Muted));
 foreach(var n in Network.Adapters())list.Children.Add(Flag(n.Name+"   ·   "+n.Description,o.Ids.Contains(n.Id),on=>{o.Ids=on?o.Ids.Append(n.Id).Distinct().ToArray():o.Ids.Where(id=>id!=n.Id).ToArray();engine.Restart();}));
 return Card(list);
 }
 Border Database(){
 var label=Text("",13,Accent);
 async void Update(string? path){
 label.Text="Загрузка и проверка…";
 try{await Task.Run(()=>engine.Geo.Install(path));o.AutoGeo=path==null;o.Save();label.Text="Готово  ·  "+engine.Geo.Date;}
 catch(Exception e){label.Text=e.Message;}
 }
 return Card(Text("Геолокация IP",18,Ink,true),Live(()=>"DB-IP Country Lite   ·   "+engine.Geo.Date),Text("Определение страны выполняется локально. Без базы внешние адреса попадут в неизвестные. При загрузке с сайта включится ежемесячное обновление.",13,Muted),
 Line(Btn("Скачать DB-IP Lite",()=>Update(null),true),Btn("Выбрать MMDB",()=>{var d=new OpenFileDialog{Filter="MaxMind DB|*.mmdb"};if(d.ShowDialog()==true)Update(d.FileName);}),Btn("IP Geolocation by DB-IP",()=>OpenUrl("https://db-ip.com/"))),label,
 Flag("Ежемесячное обновление DB-IP",o.AutoGeo,x=>o.AutoGeo=x));
 }
 Border Tariff()=>Card(Text("Симуляция тарифа",18,Ink,true),Text("Изменения применяются при выходе из поля. История пересчитывается автоматически.",12,Muted),
 Line(Field("Лимит, ГБ",o.Limit,s=>o.Limit=Number(s,.001m)),Field("Цена, ₽/ГБ",o.Price,s=>o.Price=Number(s)),Field("Начало, день месяца",o.Day,s=>o.Day=(int)Number(s,1,31)),Field("Бюджет, ₽",o.Budget,s=>o.Budget=Number(s,.01m)),Field("Видео, Мбит/с",o.Video,s=>o.Video=Number(s,.01m))),
 Line(Flag("Только входящий",o.InOnly,v=>o.InOnly=v),Flag("Округлять вверх до ГБ",o.Round,v=>o.Round=v),Flag("С первого байта",o.AllPaid,v=>o.AllPaid=v)),
 Line(Field("Пороги в % через пробел",o.Thresholds,s=>{foreach(var part in s.Split(' ',StringSplitOptions.RemoveEmptyEntries))Number(part,1,10000);o.Thresholds=s;}),Field("Звуковой порог, ₽",o.Bell,s=>o.Bell=Number(s,.01m))));
 Border Appearance(bool wizard)=>Card(Text("Оформление",18,Ink,true),Line(Flag("Светлая тема",o.Light,v=>{o.Light=v;Theme();if(wizard)Wizard(3);else Go(page);}),Flag("Сатирический режим",o.Humor,v=>{o.Humor=v;if(!wizard)Go(page);}),Flag("МиБ / ГиБ",o.Binary,v=>o.Binary=v),Flag("Мбит/с",o.Bits,v=>o.Bits=v)));
 void Wizard(int step){
 updates.Clear();
 var panel=Stack(new Image{Source=Icon,Height=78,HorizontalAlignment=HorizontalAlignment.Left,Margin=M(10)},Text("РосТрафикНадзор",32,Ink,true),Text("Локальная статистика сети   /   Шаг "+(step+1)+" из 4",15,Accent));
 panel.MaxWidth=780;panel.Margin=M(28);
 if(step==0&&!Network.Installed)panel.Children.Add(Driver());
 panel.Children.Add(step switch{0=>Adapters(),1=>Database(),2=>Tariff(),_=>Appearance(true)});
 var buttons=Line();if(step>0)buttons.Children.Add(Btn("Назад",()=>Wizard(step-1)));
 buttons.Children.Add(Btn(step==3?"Начать мониторинг":"Продолжить",()=>{if(step<3)Wizard(step+1);else{o.Configured=true;o.Save();engine.Pause(false);Go(0);}},true));
 panel.Children.Add(buttons);Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};Fade(panel);
 }
 void Settings(){
 const string path=@"Software\Microsoft\Windows\CurrentVersion\Run";
 using var key=Registry.CurrentUser.OpenSubKey(path);
 Add(Appearance(false),Card(Flag("Запускать вместе с Windows",key?.GetValue("RosTrafficMonitor")!=null,on=>{using var k=Registry.CurrentUser.CreateSubKey(path);if(on)k.SetValue("RosTrafficMonitor","\""+Environment.ProcessPath+"\" --tray");else k.DeleteValue("RosTrafficMonitor",false);}),Field("Хранить дней, 0 — бессрочно",o.Keep,s=>o.Keep=(int)Number(s,0,36500)),Line(Btn("Экспорт CSV",()=>Export(false)),Btn("Экспорт JSON",()=>Export(true)),Btn("Очистить статистику",()=>{if(MessageBox.Show("Удалить все измерения, уведомления и награды?","РТН",MessageBoxButton.YesNo)==MessageBoxResult.Yes){engine.Reset();state=new();state.Save();Go(0);}}))));
 if(!Network.Installed)Add(Driver());
 Add(Adapters(),Database(),WidgetOptions(),Card(Text("Диагностика",18),Live(()=>$"Очередь {engine.Net.Queue.Reader.Count}   ·   Пропуски {engine.Net.Lost}   ·   Npcap {engine.Net.Dropped}"),Live(()=>$"Захват IP {vm.Size(engine.Net.Seen)}   ·   Windows {vm.Size(engine.Net.WindowsBytes)}   ·   RAM {vm.Size(Environment.WorkingSet)}"),Text("Windows учитывает служебный обмен и канальные заголовки. Сравнение приблизительное из-за разных интервалов опроса, LSO/RSC и переподключений. VPN может скрыть назначения и процессы.",13,Muted),Btn("Открыть папку данных",()=>OpenUrl(Home)),Btn("Завершить работу",Quit)));
 }
 void Export(bool json){
 var dlg=new SaveFileDialog{Filter=json?"JSON|*.json":"CSV|*.csv",FileName="RTN-"+DateTime.Now.ToString("yyyyMMdd")};
 if(dlg.ShowDialog()!=true)return;
 var rows=vm.S.History.Select(r=>new{Utc=DateTimeOffset.FromUnixTimeSeconds(r.K.T).UtcDateTime,Category=Neutral[r.Cat],r.K.Country,r.K.App,r.V.Down,r.V.Up});
 if(json)File.WriteAllText(dlg.FileName,JsonSerializer.Serialize(rows));
 else File.WriteAllLines(dlg.FileName,rows.Select(r=>$"{r.Utc:O};{r.Category};{r.Country};\"{("=+-@".Contains(r.App.FirstOrDefault())?"'":"")+r.App.Replace("\"","\"\"")}\";{r.Down};{r.Up}").Prepend("UTC;Category;Country;App;Down;Up"),new System.Text.UTF8Encoding(true));
 }
}

