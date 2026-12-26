using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Buffers.Binary;
using System.Threading.Channels;
using SharpPcap;
using SharpPcap.LibPcap;
using PacketDotNet;
namespace RTN;

readonly record struct Flow(IPAddress LocalIp,int Port,IPAddress Remote,int Peer,int Protocol);
readonly record struct Frame(Flow Socket,bool Incoming,int Size,long Time);
static class Decoder {
 static int U(ReadOnlySpan<byte> b)=>BinaryPrimitives.ReadUInt16BigEndian(b);
 public static bool Parse(ReadOnlySpan<byte> data,LinkLayers link,HashSet<IPAddress> mine,long time,out Frame frame){
 frame=default;
 if(link==LinkLayers.Ethernet){
 if(data.Length<14)return false;
 int ether=U(data[12..]); data=data[14..];
 while(ether is 0x8100 or 0x88a8){if(data.Length<4)return false;ether=U(data[2..]);data=data[4..];}
 if(ether is not (0x0800 or 0x86dd))return false;
 }else if(link!=LinkLayers.Raw)return false;
 if(data.Length<20)return false;
 int len,h,p; IPAddress src,dst;
 switch(data[0]>>4){
 case 4:
 h=(data[0]&15)*4;len=U(data[2..]);if(h<20||len<h)return false;
 src=new(data.Slice(12,4));dst=new(data.Slice(16,4));p=(U(data[6..])&8191)==0?data[9]:0;break;
 case 6 when data.Length>=40:
 h=40;len=40+U(data[4..]);p=data[6];src=new(data.Slice(8,16));dst=new(data.Slice(24,16));break;
 default:return false;
 }
 bool outbound=mine.Contains(src), inbound=mine.Contains(dst);
 if(!outbound&&!inbound)return false;
 int a=0,b=0;
 if(p is 6 or 17 && Math.Min(data.Length,len)>=h+4){a=U(data[h..]);b=U(data[(h+2)..]);}
 frame=new(outbound?new(src,a,dst,b,p):new(dst,b,src,a,p),!outbound,len,time);
 return true;
 }
 public static IPAddress Clean(IPAddress ip)=>ip.AddressFamily==AddressFamily.InterNetworkV6&&ip.ScopeId!=0?new(ip.GetAddressBytes()):ip;
}
sealed class Network {
 public static NetworkInterface[] Adapters()=>NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.NetworkInterfaceType!=NetworkInterfaceType.Loopback).ToArray();
 [DllImport("iphlpapi.dll")] static extern uint GetIfEntry2([In,Out] byte[] row);
 static bool Hardware(NetworkInterface n){
 // MIB_IF_ROW2 on win-x64: interface index at +8, InterfaceAndOperStatusFlags at +1152.
 var row=new byte[2048];
 try{var p=n.GetIPProperties();int index=p.GetIPv4Properties()?.Index??p.GetIPv6Properties()!.Index;
 BitConverter.TryWriteBytes(row.AsSpan(8),index);
 if(GetIfEntry2(row)==0)return (row[1152]&1)!=0;
 }catch(NetworkInformationException){}
 return true;
 }
 public static bool Physical(NetworkInterface n)=>Hardware(n)&&n.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211 or NetworkInterfaceType.GigabitEthernet && !System.Text.RegularExpressions.Regex.IsMatch(n.Description+" "+n.Name,"virtual|miniport|WAN |vEthernet|vpn|wireguard|wintun|TAP-|docker|hyper-v|vmware|WSL|tailscale|tunnel|zerotier|hamachi",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
 public static bool Installed=>File.Exists(Path.Combine(Environment.SystemDirectory,"Npcap","wpcap.dll"));
 public readonly Channel<Frame> Queue=Channel.CreateBounded<Frame>(new BoundedChannelOptions(65536){SingleReader=true});
 readonly Dictionary<string,(LibPcapLiveDevice device,string ips,long baseline)> opened=new();
 public volatile bool Paused,Active;
 public volatile string Status="",Fault="";
 public long Lost,Dropped,WindowsBytes,Seen;
 long closedDrops;
 public volatile string[] Selected=[];
 public void Refresh(bool restart=false){
 try{
 var all=Adapters().Where(n=>n.OperationalStatus==OperationalStatus.Up).ToArray();
 var ids=Selected;
 var desired=all.Where(n=>ids.Length==0?Physical(n):ids.Contains(n.Id)).ToArray();
 if(desired.Any(Physical))desired=desired.Where(Physical).ToArray();
 if(Paused||!Installed)desired=[];
 var sets=desired.ToDictionary(n=>n.Id,n=>n.GetIPProperties().UnicastAddresses.Select(a=>Decoder.Clean(a.Address)).ToHashSet());
 foreach(var pair in opened.ToArray()){
 if(restart||!sets.TryGetValue(pair.Key,out var set)||string.Join(",",set)!=pair.Value.ips||!pair.Value.device.Started){
 Close(pair.Key);}
 }
 Fault="";long drops=closedDrops,os=0;
 foreach(var n in desired){
 try{
 var s=n.GetIPStatistics();long bytes=s.BytesReceived+s.BytesSent;
 if(!opened.ContainsKey(n.Id)){
 var dev=LibPcapLiveDeviceList.New().FirstOrDefault(d=>d.Name.Contains(n.Id,StringComparison.OrdinalIgnoreCase));
 if(dev==null)continue;
 var local=sets[n.Id];
 try{
 dev.Open(new DeviceConfiguration{Mode=DeviceModes.None,ReadTimeout=250, Snaplen=128});
 var link=dev.LinkType;
 if(link!=LinkLayers.Ethernet&&link!=LinkLayers.Raw)throw new IOException(link.ToString());
 dev.OnPacketArrival+=(_,e)=>{
 if(Decoder.Parse(e.Data,link,local,Now,out var frame)){
 Interlocked.Add(ref Seen,frame.Size);
 if(!Queue.Writer.TryWrite(frame))Interlocked.Increment(ref Lost);
 }};
 dev.StartCapture();
 opened[n.Id]=(dev,string.Join(",",local),bytes);
 }catch{dev.Close();throw;}
 }
 var current=opened[n.Id];drops+=current.device.Statistics?.DroppedPackets??0;
 os+=Math.Max(0,bytes-current.baseline);
 }catch(Exception ex){Fault=ex.Message;}
 }
 WindowsBytes=os;Dropped=drops; Active=opened.Count>0;
 Status=string.Join(", ",desired.Where(n=>opened.ContainsKey(n.Id)).Select(n=>n.Name));
 }catch(Exception ex){Fault=ex.Message;Active=false;}
 }
 void Close(string id){
 var dev=opened[id].device;opened.Remove(id);
 try{closedDrops+=dev.Statistics?.DroppedPackets??0;}catch{}
 try{dev.Close();}catch(Exception e){Fault=e.Message;}
 Interlocked.Exchange(ref Seen,0);
 }
 public void Stop(){foreach(var id in opened.Keys.ToArray())Close(id);Active=false;Queue.Writer.TryComplete();}
}

