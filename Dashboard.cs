using CommunityToolkit.Mvvm.ComponentModel;
namespace RTN;
sealed class Dashboard(Engine engine,Options o):ObservableObject{
 public Snapshot S=Snapshot.Empty;
 public Row[] Rows=[],Web=[],Foreign=[];
 public Volume[] Amount=new Volume[4],Speed=new Volume[4];
 public Volume Total,Rate;
 public decimal Used,Cost,Remaining,Percent,Average,Current,Forecast;
 public DateTime Start,End;
 public int Period=2;
 public DateTime From=DateTime.Today.AddDays(-6),To=DateTime.Today;
 public long Begin,Until;
 string status="";
 public string Status{get=>status;private set=>SetProperty(ref status,value);}
 public void Update(){
 S=engine.Current;var n=engine.Net;var now=Local(S.Time);var today=now.Date;DateTime month=new(today.Year,today.Month,1);
 Start=o.Start(now);End=o.Start(now,1);
 (Begin,Until)=Period switch{
 0=>(S.Session,S.Time+1),1=>(S.Time-3600,S.Time+1),2=>(Unix(today),S.Time+1),3=>(Unix(today.AddDays(-1)),Unix(today)),
 4=>(Unix(today.AddDays(-6)),S.Time+1),5=>(Unix(month),S.Time+1),6=>(Unix(month.AddMonths(-1)),Unix(month)),
 7=>(0L,S.Time+1),8=>(Unix(From),Unix(To.AddDays(1))),_=>(Unix(new DateTime(today.Year,1,1)),S.Time+1)};
 Rows=S.History.Between(Begin,Until).ToArray();Web=Rows.Web().ToArray();Total=Web.SumV();Rate=S.Live.Web().SumV();
 for(int i=0;i<4;i++){Amount[i]=Rows.Where(r=>r.Cat==i).SumV();Speed[i]=S.Live.Where(r=>r.Cat==i).SumV();}
 Foreign=S.History.Where(r=>r.Cat==1).ToArray();
 Used=o.Gb(Foreign.Between(Unix(Start),Unix(End)).SumV());Cost=o.Charge(Used);Remaining=Math.Max(0,o.Limit-Used);Percent=100*Used/o.Limit;
 long last=S.Time-604800,covered=S.Active(last,S.Time+1);
 Average=covered<60?-1:o.Gb(Foreign.Where(r=>r.K.T>=last).SumV())/covered;
 Current=o.Gb(Speed[1]);Forecast=Used+Math.Max(0,Average)*(Unix(End)-S.Time);
 var state=n.Paused?"Пауза":!Network.Installed?"Требуется Npcap":n.Active?"В эфире  ·  "+n.Status:"Нет активной сети";
 Status=string.Join("    /    ",new[]{state,engine.Geo.Date=="—"?"Нет базы GeoIP":"DB-IP  "+engine.Geo.Date,n.Fault,engine.Geo.Error,engine.Error}.Where(x=>x!=""));
 }
 public string Size(long bytes){
 double u=o.Binary?1024:1000;
 return bytes<u?$"{bytes} Б":bytes<u*u?$"{bytes/u:N1} "+(o.Binary?"КиБ":"КБ"):bytes<u*u*u?$"{bytes/u/u:N2} "+(o.Binary?"МиБ":"МБ"):$"{bytes/u/u/u:N3} "+(o.Binary?"ГиБ":"ГБ");
 }
 public double Scale(long v)=>v/(o.Bits?125000d:1000000d);
 public string SpeedText(long v)=>Scale(v).ToString("N3")+(o.Bits?" Мбит/с":" МБ/с");
 public string Both(Volume v)=>"↓ "+SpeedText(v.Down)+"    ↑ "+SpeedText(v.Up);
 public string Eta(decimal gb,decimal rate){
 if(gb<=0)return "Исчерпан";
 if(rate<0)return "Недостаточно данных";
 if(rate==0||gb/rate>Unix(End)-S.Time)return "После расчётного периода";
 return Local(S.Time+(long)(gb/rate)).ToString("dd MMM HH:mm");
 }
 public string BudgetEnd(decimal rate)=>o.Price==0?"—":Eta((o.AllPaid?0:o.Limit)+(o.Round?Math.Max(0,Math.Ceiling(o.Budget/o.Price)-1):o.Budget/o.Price)-Used,rate);
 public string[] Categories=>o.Humor?["Суверенный трафик","Несанкционированный импорт","Подозрительная активность","Внутренний оборот"]:Neutral;
 public static readonly string[] Neutral=["Российский","Зарубежный","Неизвестный","Локальный"];
 public static string Country(string code){
 if(code=="??")return "Не определено";if(code=="LAN")return "Локальная сеть";
 try{return new RegionInfo(code).DisplayName;}catch{return code;}
 }
 public static string AppName(string s)=>s.Length==0?"Не определено":s;
 public static string Pct(double? x)=>x==null?"Недостаточно данных":x.Value.ToString("N2")+" %";
 public static string Rank(double x)=>new[]{"Резидент Нидерландов","Зарубежный специалист","Иностранный агент","Идеологически нестабилен","Нейтральная территория","На пути к суверенитету","Ответственный гражданин","Передовик импортозамещения","Образцовый патриот","Герой Рунета","Суверенный интернет достигнут"}[new[]{5,15,30,45,55,70,85,95,99,100}.Count(v=>x>=v)];
}
