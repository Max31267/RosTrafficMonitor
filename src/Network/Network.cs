using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Buffers.Binary;
using System.Threading.Channels;
using SharpPcap;
using SharpPcap.LibPcap;
using PacketDotNet;

namespace RTN;
readonly record struct Flow(IPAddress LocalIp, int Port, IPAddress Remote, int Peer, int Protocol);
readonly record struct Frame(Flow Socket, bool Incoming, int Size, long Time, Hint? Info = null, int Generation = 0);
static class Decoder
{
    // A capture thread sees many consecutive packets for the same endpoints.
    [ThreadStatic]
    static (UInt128 key, IPAddress? ip)[]? addresses;
    static IPAddress Address(ReadOnlySpan<byte> b)
    {
        var table = addresses ??= new (UInt128, IPAddress? )[1024];
        UInt128 key = b.Length == 4 ? ((UInt128)1 << 32) | BinaryPrimitives.ReadUInt32BigEndian(b) : BinaryPrimitives.ReadUInt128BigEndian(b);
        ref var item = ref table[key.GetHashCode() & 1023];
        if (item.ip == null || item.key != key || item.ip.AddressFamily != (b.Length == 4 ? AddressFamily.InterNetwork : AddressFamily.InterNetworkV6))
            item = (key, new(b));
        return item.ip;
    }

    static int U(ReadOnlySpan<byte> b) => BinaryPrimitives.ReadUInt16BigEndian(b);
    public static bool Parse(ReadOnlySpan<byte> data, LinkLayers link, HashSet<IPAddress> mine, long time, out Frame frame)
    {
        frame = default;
        if (link == LinkLayers.Ethernet)
        {
            if (data.Length < 14)
                return false;
            int ether = U(data[12..]);
            data = data[14..];
            while (ether is 0x8100 or 0x88a8)
            {
                if (data.Length < 4)
                    return false;
                ether = U(data[2..]);
                data = data[4..];
            }

            if (ether is not (0x0800 or 0x86dd))
                return false;
        }
        else if (link != LinkLayers.Raw)
        {
            try
            {
                var packet = Packet.ParsePacket(link, data.ToArray()).Extract<IPPacket>();
                if (packet == null)
                    return false;
                return Parse(packet.HeaderData, LinkLayers.Raw, mine, time, out frame);
            }
            catch
            {
                return false;
            }
        }

        if (data.Length < 20)
            return false;
        int len, h, p;
        IPAddress src, dst;
        switch (data[0] >> 4)
        {
            case 4:
                h = (data[0] & 15) * 4;
                len = U(data[2..]);
                if (h < 20 || len < h)
                    return false;
                src = Address(data.Slice(12, 4));
                dst = Address(data.Slice(16, 4));
                p = (U(data[6..]) & 8191) == 0 ? data[9] : 0;
                break;
            case 6 when data.Length >= 40:
                h = 40;
                len = 40 + U(data[4..]);
                p = data[6];
                src = Address(data.Slice(8, 16));
                dst = Address(data.Slice(24, 16));
                break;
            default:
                return false;
        }

        bool outbound = mine.Contains(src), inbound = mine.Contains(dst);
        if (!outbound && !inbound)
            return false;
        int a = 0, b = 0;
        if (p is 6 or 17 && Math.Min(data.Length, len) >= h + 4)
        {
            a = U(data[h..]);
            b = U(data[(h + 2)..]);
        }

        frame = new(outbound ? new(src, a, dst, b, p) : new(dst, b, src, a, p), !outbound, len, time);
        if (frame.Socket.Peer is 53 or 80 or 443 or 8443)
        {
            try { frame = frame with {Info=Hostnames.Inspect(data[..Math.Min(len,data.Length)],h,p,outbound,frame.Socket.Peer,time)}; }
            catch (Exception) { /* Naming failures must not discard a valid IP frame. */ }
        }
        return true;
    }

    public static IPAddress Clean(IPAddress ip) => ip.AddressFamily == AddressFamily.InterNetworkV6 && ip.ScopeId != 0 ? new(ip.GetAddressBytes()) : ip;
}

sealed class Network
{
    public static NetworkInterface[] Adapters() => NetworkInterface.GetAllNetworkInterfaces().Where(n => n.NetworkInterfaceType != NetworkInterfaceType.Loopback).ToArray();
    [DllImport("iphlpapi.dll")]
    static extern uint GetIfEntry2([In, Out] byte[] row);
    static bool Hardware(NetworkInterface n)
    {
        // MIB_IF_ROW2 on win-x64: interface index at +8, InterfaceAndOperStatusFlags at +1152.
        var row = new byte[2048];
        try
        {
            var p = n.GetIPProperties();
            int index = p.GetIPv4Properties()?.Index ?? p.GetIPv6Properties()!.Index;
            BitConverter.TryWriteBytes(row.AsSpan(8), index);
            if (GetIfEntry2(row) == 0)
                return (row[1152] & 1) != 0;
        }
        catch (NetworkInformationException)
        {
        }

        return true;
    }

    public static bool Physical(NetworkInterface n) => Hardware(n) && n.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211 or NetworkInterfaceType.GigabitEthernet && !System.Text.RegularExpressions.Regex.IsMatch(n.Description + " " + n.Name, "WFP|QoS Packet|Npcap Packet|virtual|miniport|WAN |vEthernet|vpn|wireguard|wintun|TAP-|docker|hyper-v|vmware|WSL|tailscale|tunnel|zerotier|hamachi", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    public static bool Installed => File.Exists(Path.Combine(Environment.SystemDirectory, "Npcap", "wpcap.dll"));

    internal const int Capacity=65536;
    public readonly Channel<Frame> Queue = Channel.CreateBounded<Frame>(new BoundedChannelOptions(Capacity) {
        SingleReader=true,FullMode=BoundedChannelFullMode.Wait
    });
    public long LostBytes;
    // Capture callbacks must never wait for capacity. TryWrite reports an exact rejection.
    internal bool Enqueue(Frame frame)
    {
        Interlocked.Add(ref Seen,frame.Size);
        if(Queue.Writer.TryWrite(frame))return true;
        Interlocked.Increment(ref Lost);
        Interlocked.Add(ref LostBytes,frame.Size);
        return false;
    }
    readonly Dictionary<string, (LibPcapLiveDevice device, string ips, long baseline)> opened = new();
    public volatile bool Paused, Active;
    public volatile string Status = "", Fault = "";
    public volatile int Generation;
    public void ResetGeneration() => Interlocked.Increment(ref Generation);
    public long Lost, Dropped, WindowsBytes, Seen;
    long closedDrops, pausedBytes;
    public volatile string[] Selected = [];
    public void Refresh(bool restart = false)
    {
        try
        {
            if(Paused && opened.Count==0)
            {
                Active=false;
                Status="";
                return;
            }
            var all = Adapters().Where(n => n.OperationalStatus == OperationalStatus.Up).ToArray();
            var ids = Selected;
            var desired = all.Where(n => ids.Length == 0 ? Physical(n) : ids.Contains(n.Id)).ToArray();
            if (desired.Any(Physical))
                desired = desired.Where(Physical).ToArray();
            if (Paused && opened.Count > 0)
            {
                pausedBytes = 0;
                foreach (var n in all.Where(n => opened.ContainsKey(n.Id)))
                {
                    var stat = n.GetIPStatistics();
                    pausedBytes += Math.Max(0, stat.BytesReceived + stat.BytesSent - opened[n.Id].baseline);
                }
            }

            if (Paused || !Installed)
                desired = [];
            var sets = desired.ToDictionary(n => n.Id, n => n.GetIPProperties().UnicastAddresses.Select(a => Decoder.Clean(a.Address)).ToHashSet());
            foreach (var pair in opened.ToArray())
            {
                if (restart || !sets.TryGetValue(pair.Key, out var set) || string.Join(",", set) != pair.Value.ips || !pair.Value.device.Started)
                {
                    Close(pair.Key);
                }
            }

            Fault = "";
            long drops = closedDrops, os = 0;
            foreach (var n in desired)
            {
                try
                {
                    var s = n.GetIPStatistics();
                    long bytes = s.BytesReceived + s.BytesSent;
                    if (!opened.ContainsKey(n.Id))
                    {
                        if (opened.Count == 0)
                            Interlocked.Exchange(ref Seen, 0);
                        var dev = LibPcapLiveDeviceList.New().FirstOrDefault(d => d.Name.Contains(n.Id, StringComparison.OrdinalIgnoreCase));
                        if (dev == null)
                        {
                            Fault = "Npcap · интерфейс недоступен";
                            continue;
                        }
                        var local = sets[n.Id];
                        try
                        {
                            dev.Open(new DeviceConfiguration { Mode = DeviceModes.None, ReadTimeout = 250, Snaplen = 2048 });
                            var link = dev.LinkType;
                            dev.OnPacketArrival += (_, e) =>
                            {
                                int epoch=Generation;
                                if (Decoder.Parse(e.Data, link, local, Now, out var frame))
                                {
                                    Enqueue(frame with { Generation=epoch });
                                }
                            };
                            dev.StartCapture();
                            opened[n.Id] = (dev, string.Join(",", local), bytes);
                        }
                        catch
                        {
                            dev.Close();
                            throw;
                        }
                    }

                    var current = opened[n.Id];
                    drops += current.device.Statistics?.DroppedPackets ?? 0;
                    os += Math.Max(0, bytes - current.baseline);
                }
                catch (Exception ex)
                {
                    Fault = ex.Message;
                }
            }

            WindowsBytes = Paused ? pausedBytes : os;
            Dropped = drops;
            Active = opened.Count > 0;
            Status = string.Join(", ", desired.Where(n => opened.ContainsKey(n.Id)).Select(n => n.Name));
        }
        catch (Exception ex)
        {
            Fault = ex.Message;
            Active = false;
        }
    }

    void Close(string id)
    {
        var dev = opened[id].device;
        opened.Remove(id);
        try
        {
            closedDrops += dev.Statistics?.DroppedPackets ?? 0;
        }
        catch(Exception ex)
        {
            Fault="Npcap · "+ex.GetType().Name;
        }

        try
        {
            dev.Close();
        }
        catch (Exception e)
        {
            Fault = e.Message;
        }

        if (!Paused)
            Interlocked.Exchange(ref Seen, 0);
    }

    public void Stop()
    {
        foreach (var id in opened.Keys.ToArray())
            Close(id);
        Active = false;
        Queue.Writer.TryComplete();
    }
}

