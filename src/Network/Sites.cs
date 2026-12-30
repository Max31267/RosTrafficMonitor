using System.Buffers.Binary;
using System.Text;
namespace RTN;

readonly record struct Site(string Name, string Cdn = "");
record Answer(IPAddress Address, Site Site, long Expiry);
record Hint(string? Host = null, Answer[]? Answers = null, bool Reset = false);

static class Hostnames
{
    static readonly Lazy<HashSet<string>> suffixes = new(() =>
    {
        var set = new HashSet<string>();
        var idn = new IdnMapping();
        foreach (var line in File.ReadLines(Path.Combine(AppContext.BaseDirectory,"public_suffix_list.dat")))
        {
            if (line.Length == 0 || line.StartsWith("//")) continue;
            var part = line.TrimStart('!','*','.');
            try { set.Add(line[..(line.Length-part.Length)] + idn.GetAscii(part).ToLowerInvariant()); }
            catch (ArgumentException) { }
        }
        return set;
    });

    static readonly (string suffix, string title, string cdn)[] rules =
    [
        ("googlevideo.com","YouTube","Google"), ("ytimg.com","YouTube","Google"),
        ("youtu.be","YouTube",""), ("youtube.com","YouTube",""), ("youtube-nocookie.com","YouTube",""),
        ("ggpht.com","Google","Google"), ("gstatic.com","Google","Google"), ("googleusercontent.com","Google","Google"),
        ("steamcontent.com","Steam","Valve"), ("steamstatic.com","Steam","Valve"), ("steampowered.com","Steam",""),
        ("steamcommunity.com","Steam",""), ("steamcdn-a.akamaihd.net","Steam","Akamai"),
        ("discordapp.net","Discord","Discord"), ("discordapp.com","Discord","Discord"), ("discord.com","Discord",""),
        ("ttvnw.net","Twitch","Twitch"), ("jtvnw.net","Twitch","Twitch"), ("twitch.tv","Twitch",""),
        ("vkuseraudio.net","VK","VK"), ("userapi.com","VK","VK"), ("vk-cdn.net","VK","VK"), ("vk.com","VK",""),
        ("yastatic.net","Яндекс","Яндекс"), ("yandex.net","Яндекс",""), ("yandex.ru","Яндекс",""),
        ("nflxvideo.net","Netflix","Netflix"), ("nflximg.net","Netflix","Netflix"), ("netflix.com","Netflix",""),
        ("tiktokcdn.com","TikTok","ByteDance"), ("tiktok.com","TikTok",""),
        ("cdninstagram.com","Instagram","Meta"), ("instagram.com","Instagram",""), ("fbcdn.net","Facebook","Meta"),
        ("cloudfront.net","CloudFront","Amazon"), ("cloudflare.net","Cloudflare","Cloudflare"),
        ("cloudflare.com","Cloudflare","Cloudflare"), ("cloudflareinsights.com","Cloudflare","Cloudflare"),
        ("akamai.net","Akamai","Akamai"), ("akamaiedge.net","Akamai","Akamai"), ("akamaized.net","Akamai","Akamai"),
        ("akamaihd.net","Akamai","Akamai"), ("edgekey.net","Akamai","Akamai"), ("edgesuite.net","Akamai","Akamai"),
        ("fastly.net","Fastly","Fastly"), ("fastlylb.net","Fastly","Fastly"), ("azureedge.net","Azure CDN","Microsoft"),
        ("azurefd.net","Azure Front Door","Microsoft"), ("jsdelivr.net","jsDelivr","jsDelivr"),
        ("b-cdn.net","Bunny CDN","Bunny"), ("cdn77.org","CDN77","CDN77"), ("gcorelabs.net","Gcore","Gcore")
    ];

    public static Site Group(string host)
    {
        host = host.TrimEnd('.').ToLowerInvariant();
        if (host.Length is < 3 or > 253 || IPAddress.TryParse(host,out _) ||
            host.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '-' and not '.')) return default;
        var labels = host.Split('.');
        if (labels.Length < 2 || labels.Any(l => l.Length is 0 or > 63)) return default;
        foreach (var rule in rules)
            if (host == rule.suffix || host.EndsWith("." + rule.suffix,StringComparison.Ordinal))
                return new(rule.title,rule.cdn);
        var set = suffixes.Value;
        int n = labels.Length;
        string suffix = labels[^1];
        for (int i = n-2; i >= 0; i--)
        {
            string candidate = labels[i]+"."+suffix;
            if (set.Contains("!"+candidate)) return new(candidate);
            if (!set.Contains(candidate) && !set.Contains("*."+suffix)) return new(candidate);
            suffix = candidate;
        }
        return default;
    }

    static int U(ReadOnlySpan<byte> b,int i) => BinaryPrimitives.ReadUInt16BigEndian(b[i..]);
    public static Hint? Inspect(ReadOnlySpan<byte> ip,int h,int protocol,bool outgoing,int remote,long now)
    {
        try
        {
            if (protocol == 17 && !outgoing && remote == 53) return Dns(ip[(h+8)..],now);
            if (!outgoing || protocol != 6 || remote is not (443 or 8443 or 80) || ip.Length<h+20) return null;
            if ((ip[h+13]&2)!=0) return new(Reset:true);
            int start=h+4*(ip[h+12]>>4);
            if (start<h+20 || start>=ip.Length) return null;
            var b=ip[start..];
            if (remote==80)
            {
                if (!b.StartsWith("GET "u8) && !b.StartsWith("POST "u8) && !b.StartsWith("HEAD "u8)) return null;
                int end=b.IndexOf("\r\n\r\n"u8);
                if(end>=0)b=b[..(end+2)];
                int i=b.IndexOf("\r\nHost:"u8);
                if(i<0)return null;
                b=b[(i+7)..];int size=b.IndexOf("\r\n"u8);
                return size is >0 and <260 ? new(Encoding.ASCII.GetString(b[..size]).Trim().Split(':')[0]) : null;
            }
            if (b.Length<44 || b[0]!=22 || b[1]!=3 || b[5]!=1) return null;
            int p=44+b[43];
            p+=2+U(b,p);
            p+=1+b[p];
            int stop=Math.Min(b.Length,p+2+U(b,p)); p+=2;
            while(p+4<=stop)
            {
                int type=U(b,p),len=U(b,p+2);p+=4;
                if(p+len>stop)break;
                if(type==0 && len>=5 && b[p+2]==0)
                {
                    int size=U(b,p+3);
                    if(size<=len-5 && size<=253)return new(Encoding.ASCII.GetString(b.Slice(p+5,size)));
                }
                p+=len;
            }
        }
        catch(ArgumentOutOfRangeException) { }
        catch(IndexOutOfRangeException) { }
        return null;
    }

    static string Name(ReadOnlySpan<byte> b,ref int p)
    {
        int i=p, resume=-1;
        var name=new StringBuilder();
        for(int hops=0;hops<64 && name.Length<=253;hops++)
        {
            int size=b[i++];
            if(size==0){p=resume<0?i:resume;return name.ToString();}
            if(size>=192)
            {
                if(resume<0)resume=i+1;
                i=((size&63)<<8)+b[i]; continue;
            }
            if(size>63)break;
            if(name.Length>0)name.Append('.');
            name.Append(Encoding.ASCII.GetString(b.Slice(i,size)));i+=size;
        }
        throw new ArgumentOutOfRangeException();
    }

    static Hint? Dns(ReadOnlySpan<byte> b,long now)
    {
        if(b.Length<12 || (b[2]&0x82)!=128 || (b[3]&15)!=0 || U(b,4)!=1 || U(b,6)==0)return null;
        int p=12;
        var host=Name(b,ref p);
        var site=Group(host);
        if(site.Name==null)return null;
        p+=4;
        List<Answer> list=[];
        for(int i=0;i<Math.Min(64,U(b,6));i++)
        {
            string owner=Name(b,ref p);
            int type=U(b,p),len=U(b,p+8);
            long ttl=BinaryPrimitives.ReadUInt32BigEndian(b[(p+4)..]);
            p+=10;
            if(owner.Equals(host,StringComparison.OrdinalIgnoreCase))
            {
                if(type==5)
                {
                    int off=p;host=Name(b,ref off);
                    var alias=Group(host);
                    if(!string.IsNullOrEmpty(alias.Cdn))site=site with { Cdn=alias.Cdn };
                }
                else if((type==1&&len==4)||(type==28&&len==16))
                    list.Add(new(new IPAddress(b.Slice(p,len)),site,now+Math.Min(ttl,600)));
            }
            p+=len;
        }
        return list.Count==0?null:new(Answers:list.ToArray());
    }
}

sealed class SiteMeter
{
    internal SiteHistory? Archive;
    public void Configure(bool save)
    {
        Archive??=new SiteHistory(Guid.NewGuid().ToString("N"),save);
        Archive.Recording=save;
    }
    internal SiteHistory? Drain()
    {
        if(Archive is not {Recording:true} old)return null;
        Archive=new SiteHistory(old.Run,true);
        return old;
    }
    internal SiteHistory Snapshot()
    {
        var source=Archive!;
        var copy=new SiteHistory(source.Run,false);
        foreach(var pair in source.Pending)copy.Pending.Add(pair.Key,pair.Value);
        foreach(var pair in source.Coverage)copy.Coverage.Add(pair.Key,pair.Value);
        return copy;
    }
    internal void Retry(SiteHistory old)
    {
        if(Archive==null || Archive.Run!=old.Run)return;
        foreach(var (time,value) in old.Coverage)
            Archive.Coverage[time]=Archive.Coverage.GetValueOrDefault(time)+value;
        foreach(var (key,s) in old.Pending)
        {
            if(!Archive.Pending.TryGetValue(key,out var later))Archive.Pending[key]=s;
            else Archive.Pending[key]=later with{First=Math.Min(s.First,later.First),Last=Math.Max(s.Last,later.Last),
                Bytes=s.Bytes+later.Bytes,Peak=Math.Max(s.Peak,later.Peak)};
        }
    }
    readonly Dictionary<string,(long minute,bool partial)> latest=new();
    readonly Dictionary<Flow,(Site site,long until)> flows=new();
    readonly Dictionary<IPAddress,Answer> dns=new();
    readonly Dictionary<string,(Volume total,Volume live,HashSet<string> providers)> counts=new();
    public record Item(string Name,string Cdn,Volume Total,Volume Speed,long Peak,long Average);
    readonly Dictionary<string,long> maxima=new();
    double observed;
    public volatile Item[] Items=[];
    public void Add(Frame f,Volume bytes,bool local)
    {
        var key=f.Socket;
        if(f.Info?.Answers is {} answers)
        {
            foreach(var a in answers)
            {
                if(dns.Count>=16384)dns.Clear();
                dns[a.Address]=dns.TryGetValue(a.Address,out var old)&&old.Expiry>f.Time&&old.Site.Name!=a.Site.Name
                    ? new(a.Address,default,Math.Max(old.Expiry,a.Expiry)):a;
            }
        }
        if(local||key.Peer is not (80 or 443 or 8443)||key.Protocol is not (6 or 17))return;
        if(f.Info?.Reset==true)flows.Remove(key);
        Site site=default;
        if(f.Info?.Host is string host)
        {
            site=Hostnames.Group(host);
            if(site.Name!=null)
            {
                if(flows.Count>=32768)flows.Clear();
                flows[key]=(site,f.Time+600);
            }
        }
        else if(flows.TryGetValue(key,out var hit)&&hit.until>=f.Time)
        {
            site=hit.site;
            if(hit.until-f.Time<300)flows[key]=(site,f.Time+600);
        }
        if(dns.TryGetValue(key.Remote,out var entry)&&entry.Expiry>f.Time)
        {
            if(site.Name==null)site=entry.Site;
            else if(entry.Site.Name==site.Name && !string.IsNullOrEmpty(entry.Site.Cdn))site=entry.Site;
        }
        string name=site.Name??"";
        if(counts.Count>=4096&&!counts.ContainsKey(name))name="";
        var row=counts.GetValueOrDefault(name);
        row.providers??=new();
        if(name!=""&&!string.IsNullOrEmpty(site.Cdn))row.providers.Add(site.Cdn);
        counts[name]=(row.total+bytes,row.live+bytes,row.providers);
        Archive?.Add(f.Time,name,bytes,name==""?"":site.Cdn);
        if(Archive!=null)latest[name]=(f.Time-f.Time%60,!Archive.Recording);
        changed.Add(name);
    }
    readonly HashSet<string> changed = new();
    readonly Dictionary<string,Queue<(long time,long speed)>> series=new();
    public double[] Recent(string key,long now)
    {
        var values=new double[60];
        if(series.TryGetValue(key,out var samples))
            foreach(var (time,rate) in samples)
                if(time>now-60 && time<=now)values[59-(int)(now-time)]=rate;
        return values;
    }
    long sweep,nextFold;
    internal volatile bool SpeedOnly;
    public volatile bool Visible = true;
    public void Publish(long now,double elapsed = 1,bool active=true)
    {
        if(now>=nextFold)
        {
            nextFold=now+1800;
            Archive?.FoldVolatile(now);
        }
        if (now >= sweep)
        {
            sweep = now + 15;
            foreach(var k in flows.Where(x=>x.Value.until<now).Select(x=>x.Key).ToArray())flows.Remove(k);
            foreach(var k in dns.Where(x=>x.Value.Expiry<=now).Select(x=>x.Key).ToArray())dns.Remove(k);
        }
        if(active || changed.Count>0)
        {
            observed+=elapsed;
            if(Archive!=null)
            {
                long t=now-now%60;
                Archive.Coverage[t]=Archive.Coverage.GetValueOrDefault(t)+elapsed;
            }
        }
        foreach(var key in changed)
        {
            long rate=counts[key].live.PerSecond(elapsed).Total;
            if(Archive!=null)
            {
                var last=latest[key];
                var k=(key,last.minute,last.partial);
                if(Archive.Pending.TryGetValue(k,out var sample))
                    Archive.Pending[k]=sample with{Peak=Math.Max(rate,sample.Peak)};
            }
            maxima[key]=Math.Max(maxima.GetValueOrDefault(key),rate);
            if(!series.TryGetValue(key,out var samples))series[key]=samples=new();
            if(samples.Count>=60)samples.Dequeue();
            samples.Enqueue((now,rate));
        }
        Items=!Visible?[]:SpeedOnly
            ?changed.Select(key=>new Item(key,"",default,counts[key].live.PerSecond(elapsed),0,0)).ToArray()
            :counts.Select(x=>new Item(x.Key,string.Join(", ",x.Value.providers),x.Value.total,x.Value.live.PerSecond(elapsed),maxima.GetValueOrDefault(x.Key),x.Value.total.PerSecond(observed).Total)).ToArray();
        foreach(var key in changed)
        {
            var row=counts[key];
            counts[key]=(row.total,default,row.providers);
        }
        changed.Clear();
    }
    public void Clear(){Archive?.Pending.Clear();Archive?.Coverage.Clear();latest.Clear();observed=0;series.Clear();maxima.Clear();flows.Clear();dns.Clear();counts.Clear();changed.Clear();Items=[];}
}
