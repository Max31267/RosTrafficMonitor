using Microsoft.Win32;
using System.Net.NetworkInformation;
namespace RTN;
record Sample(long Time,Volume[] Values);
record Snapshot(long Time,Row[] History,Row[] Live,Sample[] Seconds,Dictionary<long,long> Coverage,long Streak,long Session){
 public static Snapshot Empty=>new(Now,[],[],[],new(),0,Now);
 public long Active(long from,long till)=>Coverage.Where(k=>k.Key>=from&&k.Key<till).Sum(k=>k.Value);
}
sealed class Engine:IDisposable {
 public readonly Network Net=new();
 public readonly Geo Geo=new();
 readonly Owners owners=new();
 readonly Options options;
 readonly CancellationTokenSource stop=new();
 readonly Store store=new();
 readonly Dictionary<Key,Volume> ledger;
 readonly Dictionary<long,long> coverage;
 readonly Dictionary<Key,Volume> changed=new();
 readonly Dictionary<long,long> minutes=new();
 readonly Dictionary<Key,Volume> second=new();
 readonly Queue<Sample> samples=new();
 readonly Lock gate=new();
 readonly Task capture,reader,tick;
 public volatile Snapshot Current=Snapshot.Empty;
 public volatile string Error="";
 int restart=1;
 long session=Now,streak,last=Now;
 public Engine(Options o){
 options=o;store.Compact(o.Keep);ledger=store.Read().ToDictionary(r=>r.K,r=>r.V);coverage=store.Coverage();
 // Use a fresh key for a session beginning midway through an existing minute.
 if(ledger.Keys.Any(k=>k.T==session))session++;
 Net.Selected=o.Ids;Net.Paused=!o.Configured;
 NetworkChange.NetworkAddressChanged+=Change;SystemEvents.PowerModeChanged+=Power;
 capture=Task.Run(async()=>{
 long update=0;
 while(!stop.IsCancellationRequested){
 if(Interlocked.Exchange(ref restart,0)==1)Net.Refresh(true);
 else if(Now%5==0)Net.Refresh();
 if(Net.Active)try{owners.Refresh();}catch{}
 if(o.AutoGeo&&Now>=update){
 update=Now+3600;
 if(Geo.Date=="—"||!Geo.Date.StartsWith(DateTime.UtcNow.ToString("yyyy-MM"))) _=Task.Run(async()=>{try{await Geo.Install();}catch{}});
 }
 await Task.Delay(1000);
 }
 Net.Stop();
 });
 reader=Task.Run(async()=>{
 await foreach(var f in Net.Queue.Reader.ReadAllAsync()){
 var cc=Geo.Find(f.Socket.Remote);var name=owners.Get(f.Socket);
 var v=f.Incoming?new Volume(f.Size,0):new Volume(0,f.Size);
 lock(gate){
 long t=Math.Max(session,f.Time-f.Time%60);Key k=new(t,cc,name);
 ledger[k]=changed[k]=ledger.GetValueOrDefault(k)+v;
 second[k]=second.GetValueOrDefault(k)+v;
 }
 }
 });
 tick=Task.Run(async()=>{
 long flush=Now;DateTime today=DateTime.Today;
 while(!stop.IsCancellationRequested){
 try{
 Publish();
 if(Now-flush>=10){Flush();flush=Now;Error="";}
 if(today!=DateTime.Today){
 Flush();lock(gate){store.Compact(options.Keep);ledger.Clear();foreach(var r in store.Read())ledger[r.K]=r.V;}today=DateTime.Today;
 }
 }catch(Exception e){Error=e.Message;}
 await Task.Delay(1000);
 }
 });
 }
 void Change(object? s,EventArgs e)=>Restart();
 void Power(object sender,PowerModeChangedEventArgs e){if(e.Mode==PowerModes.Resume)Restart();}
 public void Restart(){Net.Selected=options.Ids;Interlocked.Exchange(ref restart,1);}
 public void Pause(bool pause){Net.Paused=pause;Restart();}
 static Row[] Rows(Dictionary<Key,Volume> source)=>source.Select(k=>new Row(k.Key,k.Value)).ToArray();
 void Publish(){
 long now=Now;
 lock(gate){
 var rows=Rows(second);second.Clear();
 if(Net.Active&&!Net.Paused&&now-last is >0 and <=2){
 for(long t=last;t<now;t++){long m=t-t%60;minutes[m]=coverage[m]=Math.Min(60,coverage.GetValueOrDefault(m)+1);streak++;}
 }else if(!Net.Active||now-last>2||Net.Paused)streak=0;
 last=now;
 var values=new Volume[4];foreach(var r in rows)values[r.Cat]+=r.V;
 samples.Enqueue(new(now,values));while(samples.Count>3600||samples.Peek().Time<now-3600)samples.Dequeue();
 Current=new(now,Rows(ledger),rows,samples.ToArray(),new(coverage),streak,session);
 }}
 readonly Lock writing=new();
 void Flush(){
 lock(writing){
 Dictionary<Key,Volume> b;Dictionary<long,long> m;
 lock(gate){b=new(changed);m=new(minutes);}
 if(b.Count+m.Count==0)return;
 store.Write(b,m);
 lock(gate){foreach(var (k,v) in b)if(changed[k]==v)changed.Remove(k);foreach(var (k,n) in m)if(minutes[k]==n)minutes.Remove(k);}
 }}
 public void Reset(){lock(writing)lock(gate){
 store.Reset();ledger.Clear();coverage.Clear();samples.Clear();changed.Clear();minutes.Clear();second.Clear();session=Now;streak=0;Current=Snapshot.Empty;
 }}
 public void Dispose(){
 NetworkChange.NetworkAddressChanged-=Change;SystemEvents.PowerModeChanged-=Power;
 stop.Cancel();Task.WaitAll(capture,reader,tick);
 Flush();store.Dispose();Geo.Dispose();stop.Dispose();
 }
}
