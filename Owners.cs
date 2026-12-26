namespace RTN;
sealed class Owners
{
    [DllImport("iphlpapi.dll")]
    static extern uint GetExtendedTcpTable(IntPtr data, ref int length, bool sort, int family, int type, int reserved);
    [DllImport("iphlpapi.dll")]
    static extern uint GetExtendedUdpTable(IntPtr data, ref int length, bool sort, int family, int type, int reserved);
    volatile Dictionary<Flow, string> table = new();
    public string Get(Flow f)
    {
        var snapshot = table;
        if (f.Port == 0)
            return "";
        if (f.Protocol == 6)
            return snapshot.GetValueOrDefault(f, "");
        var any = f.LocalIp.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork ? IPAddress.Any : IPAddress.IPv6Any;
        var key = f with
        {
            Remote = any,
            Peer = 0
        };
        var exact = snapshot.GetValueOrDefault(key);
        var wild = snapshot.GetValueOrDefault(key with { LocalIp = any });
        return exact != null && wild != null && exact != wild ? "" : exact ?? wild ?? "";
    }

    public void Refresh()
    {
        var rows = new Dictionary<Flow, int>();
        foreach (bool tcp in new[]
        {
            true,
            false
        }

        )
            foreach (bool v6 in new[]
            {
                false,
                true
            }

            )
            {
                int size = 0, af = v6 ? 23 : 2;
                uint Read(IntPtr ptr) => tcp ? GetExtendedTcpTable(ptr, ref size, false, af, 5, 0) : GetExtendedUdpTable(ptr, ref size, false, af, 1, 0);
                Read(0);
                if (size < 4 || size > 32_000_000)
                    continue;
                var mem = Marshal.AllocHGlobal(size);
                try
                {
                    if (Read(mem) != 0)
                        continue;
                    int step = tcp ? (v6 ? 56 : 24) : (v6 ? 28 : 12);
                    var bytes = new byte[size];
                    Marshal.Copy(mem, bytes, 0, size);
                    int count = Math.Min(BitConverter.ToInt32(bytes), (size - 4) / step);
                    for (int i = 0; i < count; i++)
                    {
                        int pos = 4 + i * step, start = pos + (tcp && !v6 ? 4 : 0), offset = v6 ? 20 : 4;
                        IPAddress Address(int x) => new(bytes.AsSpan(x, v6 ? 16 : 4));
                        int Port(int x) => bytes[x] * 256 + bytes[x + 1];
                        int remote = start + offset + 4;
                        var key = new Flow(Address(start), Port(start + offset), tcp ? Address(remote) : v6 ? IPAddress.IPv6Any : IPAddress.Any, tcp ? Port(remote + offset) : 0, tcp ? 6 : 17);
                        int pid = BitConverter.ToInt32(bytes, pos + step - 4);
                        rows[key] = rows.TryGetValue(key, out var old) && old != pid ? 0 : pid;
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(mem);
                }
            }

        var names = new Dictionary<int, string>();
        var needed = rows.Values.ToHashSet();
        // One system process snapshot instead of querying process metadata per connection.
        foreach (var proc in Process.GetProcesses())
        {
            using (proc)
            {
                try
                {
                    if (proc.Id > 0 && needed.Contains(proc.Id))
                        names[proc.Id] = proc.ProcessName + ".exe";
                }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
            }
        }
        table = rows.ToDictionary(x => x.Key, x => names.GetValueOrDefault(x.Value, ""));
    }
}
