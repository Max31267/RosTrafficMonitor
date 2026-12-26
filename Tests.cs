namespace RTN;
static class Tests
{
    public static int Run()
    {
        Home = Path.Combine(Path.GetTempPath(), "rtn-" + Guid.NewGuid());
        Directory.CreateDirectory(Home);
        var log = new List<string>();
        void Test(bool ok, string name)
        {
            if (!ok)
                throw new Exception(name);
            log.Add("OK " + name);
        }

        try
        {
            using var geo = new Geo();
            foreach (string s in "10.0.0.1 192.168.3.4 100.64.1.1 127.0.0.1 224.1.1.2 ::1 fe80::1 fc00::1 ff02::1 ::ffff:192.168.0.1 2001:db8::1".Split())
                Test(geo.Find(IPAddress.Parse(s)) == "LAN", s);
            Test(geo.Find(IPAddress.Parse("8.8.8.8")) == "??", "offline");
            if (File.Exists("test.zip"))
            {
                using (var z = new System.IO.Compression.GZipStream(File.OpenRead("test.zip"), System.IO.Compression.CompressionMode.Decompress))
                using (var f = File.Create(FileAt("test.mmdb")))
                    z.CopyTo(f);
                geo.Install(FileAt("test.mmdb")).GetAwaiter().GetResult();
                Test(geo.Find(IPAddress.Parse("77.88.8.8")) == "RU", "DB-IP RU");
                Test(geo.Find(IPAddress.Parse("8.8.8.8")) != "??", "cache invalidated");
                File.WriteAllText(FileAt("bad"), "bad");
                try
                {
                    geo.Install(FileAt("bad")).GetAwaiter().GetResult();
                }
                catch
                {
                }

                Test(geo.Find(IPAddress.Parse("77.88.8.8")) == "RU", "bad update");
            }

            foreach (bool six in new[]
            {
                true,
                false
            }

            )
                foreach (bool incoming in new[]
                {
                    true,
                    false
                }

                )
                {
                    byte[] b = new byte[64];
                    b[12] = (byte)(six ? 134 : 8);
                    b[13] = (byte)(six ? 221 : 0);
                    b[14] = (byte)(six ? 96 : 69);
                    b[six ? 18 : 16] = 5;
                    b[six ? 20 : 23] = 17;
                    var ip = IPAddress.Parse(six ? "2001:db8::1" : "192.168.1.1");
                    var peer = IPAddress.Parse(six ? "2606:4700:4700::1111" : "8.8.8.8");
                    (incoming ? peer : ip).GetAddressBytes().CopyTo(b, six ? 22 : 26);
                    (incoming ? ip : peer).GetAddressBytes().CopyTo(b, six ? 38 : 30);
                    Test(Decoder.Parse(b, PacketDotNet.LinkLayers.Ethernet, [ip], 0, out var f) && f.Size == (six ? 1320 : 1280) && f.Incoming == incoming && f.Socket.Remote.Equals(peer), "truncated IP " + six + " in " + incoming);
                    Test(!Decoder.Parse(b, PacketDotNet.LinkLayers.Ethernet, [], 0, out _), "other host");
                }

            var o = new Options
            {
                Day = 31
            };
            Test(o.Start(new(2024, 2, 28)) == new DateTime(2024, 1, 31) && o.Start(new(2024, 2, 29), 1) == new DateTime(2024, 3, 31), "leap cycle");
            Test(o.Charge(50.1m) == 15, "cost");
            o.Round = true;
            Test(o.Charge(50.1m) == 150, "ceil");
            Key k = new(Now, "RU", "");
            Dictionary<Key, Volume> batch = new()
            {
                [k] = new(100, 300),
                [new(Now, "LAN", "")] = new(400, 200),
                [new(Now, "??", "")] = new(100, 0)
            };
            using (var s = new Store())
            {
                s.Write(batch, new() { [0] = 10 }, new() { [0] = [400, 0, 100, 600, 500] });
                s.Write(batch, new() { [0] = 10 });
            }

            using (var s = new Store())
            {
                Test(s.Peaks()[0][4] == 500, "persistent peak");
                var web = s.Read().Web().ToArray();
                Test(web.SumV().Total == 500 && s.Coverage()[0] == 10, "reopen / idempotent / LAN");
                Test(web.Index() == 100 && Stats.Share(400, 500) == 80 && Stats.Share(0, 0) == 0, "percent");
                s.Compact(365);
                Test(s.Read().Count() == 3, "retention");
            }

            Test(Dashboard.Rank(4.999)!=Dashboard.Rank(5)&&Dashboard.Rank(99.99)!=Dashboard.Rank(100),"index boundaries");
            Test(Array.Empty<Row>().Index()==null,"empty index");
            Test(!Decoder.Parse(new byte[8],PacketDotNet.LinkLayers.Ethernet,[],0,out _),"short frame");
            o.AllPaid=true;o.Round=false;o.InOnly=true;
            Test(o.Charge(o.Gb(new(1000000000,2000000000)))==150,"incoming only");
            var tariffs=new Options();
            var jan=Unix(new DateTime(2026,1,6));var feb=Unix(new DateTime(2026,2,6));
            Row[] monthly=[new(new(jan,"NL",""),new(51000000000,0)),new(new(feb,"US",""),new(52000000000,0))];
            Test(tariffs.Cost(monthly,jan,feb+1)==450,"monthly reset");
            Test(tariffs.Cost(monthly,feb,feb+1)==300,"cost allocation");
            Test(!new Options().Sounds,"sound opt in");
            new Owners().Refresh();
            Test(true, "Windows IP Helper");
            File.WriteAllLines("tests.log", log);
            return 0;
        }
        catch (Exception e)
        {
            log.Add(e.ToString());
            File.WriteAllLines("tests.log", log);
            return 1;
        }
    }
}

