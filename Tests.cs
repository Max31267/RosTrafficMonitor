namespace RTN;
static class Tests{
 public static int Run(){
 Home=Path.Combine(Path.GetTempPath(),"rtn-"+Guid.NewGuid());Directory.CreateDirectory(Home);
 var log=new List<string>();
 void Test(bool ok,string name){if(!ok)throw new Exception(name);log.Add("OK "+name);}
 try{
 using var geo=new Geo();
 foreach(string s in "10.0.0.1 192.168.3.4 100.64.1.1 127.0.0.1 224.1.1.2 ::1 fe80::1 fc00::1 ff02::1 ::ffff:192.168.0.1 2001:db8::1".Split())Test(geo.Find(IPAddress.Parse(s))=="LAN",s);
 Test(geo.Find(IPAddress.Parse("8.8.8.8"))=="??","offline");
 if(File.Exists("test.zip")){
 using(var z=new System.IO.Compression.GZipStream(File.OpenRead("test.zip"),System.IO.Compression.CompressionMode.Decompress))
 using(var f=File.Create(FileAt("test.mmdb")))z.CopyTo(f);
 geo.Install(FileAt("test.mmdb")).GetAwaiter().GetResult();
 Test(geo.Find(IPAddress.Parse("77.88.8.8"))=="RU","DB-IP RU");
 Test(geo.Find(IPAddress.Parse("8.8.8.8"))!="??","cache invalidated");
 File.WriteAllText(FileAt("bad"),"bad");try{geo.Install(FileAt("bad")).GetAwaiter().GetResult();}catch{}
 Test(geo.Find(IPAddress.Parse("77.88.8.8"))=="RU","bad update");
 }
 foreach(bool six in new[]{true,false})foreach(bool incoming in new[]{true,false}){
 byte[] b=new byte[64];b[12]=(byte)(six?134:8);b[13]=(byte)(six?221:0);b[14]=(byte)(six?96:69);b[six?18:16]=5;b[six?20:23]=17;
 var ip=IPAddress.Parse(six?"2001:db8::1":"192.168.1.1");var peer=IPAddress.Parse(six?"2606:4700:4700::1111":"8.8.8.8");
 (incoming?peer:ip).GetAddressBytes().CopyTo(b,six?22:26);(incoming?ip:peer).GetAddressBytes().CopyTo(b,six?38:30);
 Test(Decoder.Parse(b,PacketDotNet.LinkLayers.Ethernet,[ip],0,out var f)&&f.Size==(six?1320:1280)&&f.Incoming==incoming&&f.Socket.Remote.Equals(peer),"truncated IP "+six+" in "+incoming);
 Test(!Decoder.Parse(b,PacketDotNet.LinkLayers.Ethernet,[],0,out _),"other host");
 }
 var o=new Options{Day=31};Test(o.Start(new(2024,2,28))==new DateTime(2024,1,31)&&o.Start(new(2024,2,29),1)==new DateTime(2024,3,31),"leap cycle");
 Test(o.Charge(50.1m)==15,"cost");o.Round=true;Test(o.Charge(50.1m)==150,"ceil");
 Key k=new(Now,"RU","");Dictionary<Key,Volume> batch=new(){[k]=new(100,300),[new(Now,"LAN","")]=new(400,200),[new(Now,"??","")]=new(100,0)};
 using(var s=new Store()){s.Write(batch,new(){[0]=10});s.Write(batch,new(){[0]=10});}
 using(var s=new Store()){
 var web=s.Read().Web().ToArray();Test(web.SumV().Total==500&&s.Coverage()[0]==10,"reopen / idempotent / LAN");
 Test(web.Index()==100&&Stats.Share(400,500)==80&&Stats.Share(0,0)==0,"percent");
 s.Compact(365);Test(s.Read().Count()==3,"retention");
 }
 new Owners().Refresh();Test(true,"Windows IP Helper");
 File.WriteAllLines("tests.log",log);return 0;
 }catch(Exception e){log.Add(e.ToString());File.WriteAllLines("tests.log",log);return 1;}
 }
}
