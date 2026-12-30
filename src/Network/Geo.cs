using MaxMind.Db;
using System.IO.Compression;
using System.Net.Http;

namespace RTN;
sealed class Geo : IDisposable
{
    static readonly IPNetwork[] special = "0.0.0.0/8 10.0.0.0/8 100.64.0.0/10 127.0.0.0/8 169.254.0.0/16 172.16.0.0/12 192.0.0.0/24 192.0.2.0/24 192.88.99.0/24 192.168.0.0/16 198.18.0.0/15 198.51.100.0/24 203.0.113.0/24 224.0.0.0/3 ::/96 64:ff9b::/96 64:ff9b:1::/48 100::/64 2001:2::/48 2001:10::/28 2001:20::/28 2001:db8::/32 3fff::/20 fc00::/7 fe80::/10 fec0::/10 ff00::/8".Split().Select(IPNetwork.Parse).ToArray();
    static readonly HttpClient http = new(new RequestLog("База стран"))
    {
        Timeout = TimeSpan.FromMinutes(3)
    };
    Reader? db;
    readonly Lock gate = new();
    readonly Dictionary<IPAddress, LinkedListNode<(IPAddress ip, string code)>> cache = new();
    readonly LinkedList<(IPAddress ip, string code)> order = new();
    readonly CancellationTokenSource lifetime = new();
    readonly SemaphoreSlim write = new(1);
    readonly string path = FileAt("country.mmdb");
    public volatile string Error = "";
    public string Date
    {
        get
        {
            lock (gate)
                return db?.Metadata.BuildDate.ToString("yyyy-MM-dd") ?? "—";
        }
    }

    public Geo()
    {
        if (File.Exists(path))
            try
            {
                db = Check(path);
            }
            catch (Exception e)
            {
                Error = e.Message;
            }
    }

    static string Lookup(Reader? reader, IPAddress ip)
    {
        var row = reader?.Find<Dictionary<string, object>>(ip);
        if (row?.GetValueOrDefault("country")is IDictionary<string, object> country && country.TryGetValue("iso_code", out var val) && val is string code && code.Length == 2 && code.All(char.IsAsciiLetterUpper) && code != "ZZ")
            return code;
        return "??";
    }

    static Reader Check(string file)
    {
        var r = new Reader(file, FileAccessMode.Memory);
        try
        {
            if (new[]
            {
                "8.8.8.8",
                "1.1.1.1",
                "77.88.8.8",
                "2606:4700:4700::1111"
            }.All(x => Lookup(r, IPAddress.Parse(x)) == "??"))
                throw new InvalidDataException("MMDB • country.iso_code");
            return r;
        }
        catch
        {
            r.Dispose();
            throw;
        }
    }

    public string Find(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6)
            ip = ip.MapToIPv4();
        lock (gate)
        {
            if (cache.TryGetValue(ip, out var n))
            {
                order.Remove(n);
                order.AddFirst(n);
                return n.Value.code;
            }

            string code = "??";
            try
            {
                bool local=false;
                foreach(var range in special)
                    if(range.Contains(ip)){local=true;break;}
                code=local ? "LAN" : Lookup(db,ip);
            }
            catch (Exception e)
            {
                Error = e.Message;
            }

            if (cache.Count >= 32768)
            {
                cache.Remove(order.Last!.Value.ip);
                order.RemoveLast();
            }

            cache[ip] = order.AddFirst((ip, code));
            return code;
        }
    }

    public async Task Install(string? source = null, CancellationToken online=default)
    {
        using var linked=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token,online);
        var cancel = linked.Token;
        await write.WaitAsync(cancel).ConfigureAwait(false);
        var tmp = path + ".next";
        try
        {
            if (source != null)
                File.Copy(source, tmp, true);
            else
            {
                var page = await http.GetStringAsync("https://db-ip.com/db/download/ip-to-country-lite",cancel).ConfigureAwait(false);
                var url = System.Text.RegularExpressions.Regex.Match(page, @"https://download\.db-ip\.com/free/dbip-country-lite-\d{4}-\d{2}\.mmdb\.gz").Value;
                if (url == "")
                    throw new InvalidDataException("DB-IP Lite MMDB");
                using var network = await http.GetStreamAsync(url,cancel).ConfigureAwait(false);
                using var gz = new GZipStream(network, CompressionMode.Decompress);
                using var output = File.Create(tmp);
                await gz.CopyToAsync(output,cancel).ConfigureAwait(false);
            }

            cancel.ThrowIfCancellationRequested();
            var next = Check(tmp);
            lock (gate)
            {
                try
                {
                    File.Move(tmp, path, true);
                }
                catch
                {
                    next.Dispose();
                    throw;
                }

                db?.Dispose();
                db = next;
                cache.Clear();
                order.Clear();
                Error = "";
            }
        }
        catch (Exception e)
        {
            Error = e.Message;
            throw;
        }
        finally
        {
            write.Release();
        }
    }

    public void Cancel() => lifetime.Cancel();

    public void Dispose()
    {
        Cancel();
        write.Wait();
        try { lock (gate) db?.Dispose(); }
        finally { write.Release(); lifetime.Dispose(); }
    }
}
