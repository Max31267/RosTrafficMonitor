namespace RTN;
sealed class Journal{
 public Dictionary<int,DateTime> Won{get;set;}=new();
 public HashSet<string> Notices{get;set;}=[];
 public List<string> History{get;set;}=[];
 public void Save()=>Atomic(FileAt("journal.json"),this);
}
record Goal(int Id,string Name,string Detail,double Value,double Target,int Rarity);
partial class Shell{
 Journal state=Load<Journal>("journal.json");
 long lastNotice,lastEval;
 bool first=true;
 int activity;
 string partner="";
 List<Goal> Goals(){
 var goals=new List<Goal>();
 void G(string title,string detail,double value,double target=1,int rarity=0)=>goals.Add(new(goals.Count,title,detail,value,target,rarity));
 var web=vm.S.History.Web().ToArray();var f=vm.Foreign;var volume=f.SumV();
 var countries=web.Where(r=>r.Cat<2).GroupBy(r=>r.K.Country).ToDictionary(g=>g.Key,g=>g.SumV().Total);
 var europe="AT AL AD BE BA BG BY HR CY CZ DK EE FO FI FR DE GI GR GG HU IS IE IM IT JE LV LI LT LU MT MD MC ME NL MK NO PL PT RO SM RS SK SI ES SE CH UA GB VA XK".Split();
 var days=web.GroupBy(r=>r.At.Date).OrderBy(g=>g.Key).ToArray();
 var completed=days.Where(g=>g.Key<DateTime.Today&&g.Where(r=>r.Cat<2).SumV().Total>=1e9).Select(g=>g.Index()).ToArray();
 var costs=o.Cost(f,0,vm.S.Time+1);
 var active=vm.S.Coverage.Values.Sum();
 double gb=volume.Total/1e9;
 G("Первый контакт","Передать 1 МБ за рубеж",gb*1000);
 G("Окно в Европу","1 ГБ с европейскими странами",europe.Sum(c=>countries.GetValueOrDefault(c))/1e9,1,1);
 foreach(var (country,name) in new[]{("NL","Нидерландский резидент"),("DE","Немецкое качество"),("US","Американская мечта"),("CN","Великий шёлковый путь")})G(name,"10 ГБ · "+Country(country),countries.GetValueOrDefault(country)/1e9,10,2);
 G("Кругосветное путешествие","50 стран",countries.Count,50,2);G("Глобалист","100 стран",countries.Count,100,3);
 G("Скоростной импорт","Получить 1 ГБ из-за рубежа за 59 секунд",vm.S.Seconds.Where(s=>s.Time>vm.S.Time-59).Sum(s=>s.Values[1].Down)/1e9,1,3);
 G("Налогоплательщик","Превысить лимит",vm.Used>o.Limit?1:0);
 foreach(var (value,title) in new[]{(1000,"Щедрый гражданин"),(10000,"Спонсор бюджета"),(100000,"Олигарх")})G(title,"Симуляция на "+value+" ₽",(double)costs,value,value==1000?2:4);
 G("Терабайт свободы","1 ТБ зарубежного трафика",gb,1000,3);G("Цифровой контрабандист","10 ТБ зарубежного трафика",gb,10000,4);
 G("Импортозамещение","90% РФ за сутки от 1 ГБ",completed.Max()??0,90,1);G("Яндекс одобряет","99% РФ за сутки от 1 ГБ",completed.Max()??0,99,2);
 int run=0,best=0;bool perfect=false;DateTime? prev=null;
 foreach(var d in days.Where(d=>d.Key<DateTime.Today)){
 long a=Unix(d.Key),b=Unix(d.Key.AddDays(1));
 bool clean=vm.S.Active(a,b)==b-a&&d.All(r=>r.Cat==0);
 if(clean&&d.SumV().Total>=1e9)perfect=true;
 run=clean?(prev==d.Key.AddDays(-1)?run+1:1):0;prev=d.Key;best=Math.Max(best,run);}
 G("Суверенный интернет","Полные сутки только РФ от 1 ГБ",perfect?1:0,1,4);
 G("Железный занавес","7 полных активных суток только РФ",best,7,4);
 G("Патриот на минималках","Менее 1% РФ за сутки от 1 ГБ",completed.Any(n=>n<1)?1:0,1,5);
 G("Доброе утро","Исчерпать лимит в первый день", (double)o.Gb(f.Between(Unix(vm.Start),Unix(vm.Start.AddDays(1))).SumV()),(double)o.Limit,3);
 G("Экономист","Закончить период на 99–100% лимита",f.GroupBy(r=>o.Start(r.At)).Any(g=>g.Key<vm.Start&&o.Gb(g.SumV())/o.Limit is >=.99m and <=1m)?1:0,1,5);
 G("Завод работает","24 часа подряд",vm.S.Streak,86400,2);G("Большой брат","1000 часов мониторинга",active/3600d,1000,4);
 G("Семейный бюджет","Израсходовать бюджет за один день",days.Select(g=>(double)o.Cost(f,Unix(g.Key),Unix(g.Key.AddDays(1)))).DefaultIfEmpty().Max(),(double)o.Budget,3);
 G("Первые шаги","1 МБ через интернет",web.SumV().Total/1e6);
 G("Домашняя сеть","100 МБ в локальной сети",vm.S.History.Where(r=>r.Cat==3).SumV().Total/1e6,100,1);
 G("На связи","Час наблюдений",active,3600);
 G("Ночная смена","1 ГБ с полуночи до 6 утра",web.Where(r=>r.At.Hour<6).SumV().Total/1e9,1,2);
 G("Передатчик","Отдать 5 ГБ",web.SumV().Up/1e9,5,1);
 G("Библиотекарь","Получить 100 ГБ",web.SumV().Down/1e9,100,2);
 G("Многозадачность","10 определённых приложений",web.Select(r=>r.K.App).Where(s=>s!="").Distinct().Count(),10,1);
 G("Архивариус","30 дней с активностью",days.Length,30,3);
 G("Восходящее солнце","1 ГБ с Японией",countries.GetValueOrDefault("JP")/1e9,1,2);
 G("Соседи","1 ГБ с Казахстаном",countries.GetValueOrDefault("KZ")/1e9,1,1);
 return goals;
 }
 void Notice(string text){
 state.History.Insert(0,DateTime.Now.ToString("g")+"   ·   "+text);state.History=state.History.Take(200).ToList();state.Save();
 if(o.Quiet||Full()||Now-lastNotice<60)return;
 lastNotice=Now;tray.ShowBalloonTip(4500,"РосТрафикНадзор",text,Forms.ToolTipIcon.None);
 }
 void Evaluate(){
 if(!engine.Net.Active)return;
 string Joke(string a,string b)=>o.Humor?a:b;
 if(first){first=false;if(o.Events)Notice(Joke("Система наблюдения успешно активирована","Мониторинг запущен"));}
 string cycle=vm.Start.ToString("yyyyMMdd");
 void Once(string key,string msg){if(state.Notices.Add(cycle+key))Notice(msg);}
 if(o.Alerts){
 foreach(var s in o.Thresholds.Split(' ',StringSplitOptions.RemoveEmptyEntries)){
 decimal n=Number(s,1,10000);
 if(vm.Percent>=n)Once("p"+n,o.Humor?n switch{50=>"Половина бесплатной свободы израсходована",90=>"Бесплатная свобода подходит к концу",100=>"Лимит исчерпан. Дальнейший просмотр мемов в симуляции платный",_=>$"Использовано {n}% лимита"}:$"Использовано {n}% лимита");}
 if(vm.Used>=o.Limit+100)Once("100gb",Joke("Министерство финансов выражает вам благодарность · симуляция","Превышение на 100 ГБ"));
 }
 if(o.Sounds&&vm.Cost>=o.Bell&&!o.Quiet&&!Full()&&state.Notices.Add(cycle+"sound"+Math.Floor(vm.Cost/o.Bell))){System.Media.SystemSounds.Asterisk.Play();state.Save();}
 if(o.Events){
 if(vm.S.Seconds.TakeLast(60).Sum(s=>s.Values[1].Total)>=500e6)Once("fast"+DateTime.Today.ToString("yyyyMMdd"),Joke("За минуту импортировано не менее 500 МБ","Зарубежный трафик за минуту ≥ 500 МБ"));
 if(vm.Total.Total>=1e9&&vm.Web.Index()>=95)Once("local",Joke("Ваш уровень цифрового суверенитета вызывает уважение","Индекс достиг 95%"));
 var top=vm.S.Live.Where(r=>r.Cat==1).DefaultIfEmpty().MaxBy(r=>r.V.Total).K.Country??"";
 activity=top==partner&&top!=""?activity+1:0;partner=top;
 if(activity>=300)Once("long",Joke("Зафиксировано укрепление международных отношений","5 минут связи с одной страной"));
 }
 if(Now-lastEval<5)return;lastEval=Now;
 foreach(var g in Goals())if(g.Value>=g.Target&&state.Won.TryAdd(g.Id,DateTime.Now)){
 state.Save();if(o.Medals&&o.Humor)Notice("Получена награда «"+g.Name+"»");if(page==7&&IsVisible)Go(7);}
 }
 void Awards(){
 var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
 foreach(var g in Goals()){
 bool won=state.Won.TryGetValue(g.Id,out var date);
 var icon=Text(char.ConvertFromUtf32(new[]{0xe701,0xe774,0xe80f,0xe713,0xe735,0xe909,0xe707,0xe708,0xe916,0xe8c7,0xe8c8,0xe8c9,0xe7bf,0xe753,0xe7c3,0xe73e,0xe8fb,0xe72e,0xe7ba,0xe7c9,0xe706,0xe9d2,0xe823,0xe81c,0xe825,0xe768,0xe839,0xe917,0xe708+1,0xe898,0xe896,0xe71d,0xe8b7,0xe706+5,0xe716}[g.Id]),26,won?Accent:Muted);icon.FontFamily=new("Segoe MDL2 Assets");
 var card=Card(Line(icon,Text(o.Humor?g.Name:"№ "+(g.Id+1),16,Ink,true)),Text(g.Detail),Bar(()=>won?100:100*g.Value/g.Target,colors[0]),Text(new[]{"Обычное","Необычное","Редкое","Эпическое","Легендарное","Секретное"}[g.Rarity]+"  ·  "+(won?date.ToString("g"):Pct(100*g.Value/g.Target)),12,Muted));
 if(won)Fade(card);grid.Children.Add(card);}
 Add(Text($"{state.Won.Count} / 35",22,Accent),grid);
 }
 void Messages(){
 Add(Card(Flag("Не беспокоить",o.Quiet,v=>o.Quiet=v),Flag("Лимиты",o.Alerts,v=>o.Alerts=v),Flag("Награды",o.Medals,v=>o.Medals=v),Flag("Активность",o.Events,v=>o.Events=v),Flag("Звук при переходе денежного порога",o.Sounds,v=>o.Sounds=v),Text("В полноэкранном режиме баннеры отключены. Не чаще одного баннера в минуту.",13,Muted)),Live(()=>string.Join("\n\n",state.History.DefaultIfEmpty("Пока нет событий"))));
 }
}

