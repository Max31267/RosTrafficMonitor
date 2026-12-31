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
            // The overview reads SQLite. The limits page receives past days via the collector pipe.
            var date=new DateTime(2026,12,31);
            var december=Totals.Empty with {
                Past=[new(date.AddMonths(-1),new(default,new(9_000_000_000,0),default,default)),
                      new(date.AddDays(-1),new(new(4_000_000_000,0),new(52_000_000_000,1_863_900_000),default,default))],
                Today=new(default,new(1_166_100_000,0),default,default)
            };
            using(var request=new MemoryStream())
            using(var response=new MemoryStream())
            {
                var command=JsonSerializer.SerializeToUtf8Bytes(new Command("poll"));
                request.Write(BitConverter.GetBytes(command.Length));request.Write(command);request.Position=0;
                new CollectorLink(request,response).Serve(_=>december);
                response.Position=0;
                Test(response.ReadByte()==0,"collector returns snapshot");
                var received=new CollectorLink(response,Stream.Null).Read<Totals>();
                Test(received.Past.SequenceEqual(december.Past),"collector keeps each historical date and volume");
                var meter=new TariffService();
                meter.Update(new Options(),received,date);
                Test(meter.Used==55.03m && meter.CurrentReceipt==754.50m,"December includes earlier days after UI restart");
            }
            var queueProbe=new Network();
            var probeFrame=new Frame(new Flow(IPAddress.Loopback,1,IPAddress.Loopback,2,6),false,777,Now);
            for(int i=0;i<Network.Capacity+7;i++)queueProbe.Enqueue(probeFrame);
            Test(queueProbe.Queue.Reader.Count==Network.Capacity && queueProbe.Lost==7 && queueProbe.LostBytes==5439,"bounded queue overflow measured");
            queueProbe.Stop();
            var series=new Timeline(new(),new());
            var stamp=Now-5;
            series.Record(new(stamp,[new(50,0),default,default,default],default),stamp,[50,0,0,0,50]);
            var copyLine=new Timeline(new(),new());
            copyLine.Apply(series.Delta(0,stamp));
            series.Record(new(stamp+1,[new(80,0),default,default,default],default),stamp,[80,0,0,0,80]);
            copyLine.Apply(series.Delta(stamp,stamp));
            Test(copyLine.Recent(stamp).Length==2 && copyLine.Previous(stamp)[4]==80,"incremental graph and first session bucket");
            var tue=new DateTime(2026,12,29);
            var monday=CalendarStats.Monday(tue);
            Test(monday==new DateTime(2026,12,28) && CalendarStats.Next(monday,2).AddDays(-1)==new DateTime(2027,1,3),"Monday through Sunday across year");
            Test(CalendarStats.Next(new DateTime(2028,2,1),3)==new DateTime(2028,3,1),"leap month");
            Test(new[]{1,2,28,112,800}.Select(d=>CalendarStats.Scale(tue,tue.AddDays(d))).SequenceEqual(new[]{0,1,2,3,4}),"index scale transitions");
            Row[] sample=[new(new(Unix(tue),"RU","A"),new(100,0)),new(new(Unix(tue.AddHours(4)),"US","B"),new(900,0))];
            var summary=CalendarStats.Calculate(sample,default);
            Test(summary.App=="B" && summary.Country=="US" && summary.Hours[tue.AddHours(4)]==900,"calendar leaders");
            Test(Math.Abs(sample.Index()!.Value-10)<.001,"weighted index");
            EconomyTests.Run(Test);
            Test(Shell.MapOffset(20, 120, 2, 2000, 1000) == -80, "zoom keeps cursor anchor");
            Test(Shell.MapOffset(-80, 120, .5, 1000, 1000) == 0, "zoom out centers map");
            Test(Shell.MapOffset(900, 0, 1, 1500, 1000) == 250 &&
                Shell.MapOffset(-900, 0, 1, 500, 1000) == 0, "pan stays in bounds");
            using var releases = JsonDocument.Parse("""
                [{"tag_name":"v0.9.9","draft":false,"prerelease":false},
                 {"tag_name":"v0.12.0","draft":true,"prerelease":true},
                 {"tag_name":"v0.11.0","draft":false,"prerelease":true},
                 {"tag_name":"v0.10.4","draft":false,"prerelease":false}]
                """);
            Test(ReleaseUpdates.Latest(releases.RootElement,true).GetProperty("tag_name").GetString()=="v0.11.0", "preview channel");
            Test(ReleaseUpdates.Latest(releases.RootElement,false).GetProperty("tag_name").GetString()=="v0.10.4", "stable channel");
            var prefs = new Options();
            Test(!ReleaseUpdates.Confirm(prefs, ReleaseUpdates.Choice.Skip) && prefs.AutoUpdate, "skip once");
            Test(!ReleaseUpdates.Confirm(prefs, ReleaseUpdates.Choice.Never) && !Load<Options>("settings.json").AutoUpdate, "disable startup checks");
            Test(ReleaseUpdates.Confirm(prefs, ReleaseUpdates.Choice.Install) && !prefs.AutoUpdate, "manual install");
            File.Delete(FileAt("settings.json"));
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
            Test(Hostnames.Group("img.shop.example.co.uk").Name=="example.co.uk","suffix rules");
            Test(Hostnames.Group("notgooglevideo.com").Name=="notgooglevideo.com","suffix boundary");
            var sites=new SiteMeter();
            for(int i=0;i<50;i++){
                var flow=new Flow(IPAddress.Loopback,5000+i,IPAddress.Parse("203.0.113.1"),443,6);
                sites.Add(new(flow,false,100,1,new("rr"+i+".googlevideo.com")),new(0,100),false);
                sites.Add(new(flow,true,200,2),new(200,0),false);
            }
            sites.Publish(3);
            Test(sites.Items.Single().Name=="YouTube"&&sites.Items.Single().Total.Total==15000,"50 CDN nodes, both directions");
            Test(Hostnames.Group("d1.cloudfront.net")==Hostnames.Group("d2.cloudfront.net"),"CloudFront grouping");
            sites.Clear();Test(sites.Items.Length==0,"forget session");
            var dns=Convert.FromHexString("000000000000000000018180000100010000000003777777076578616D706C6503636F6D0000010001C00C000100010000003C0004CB007101");
            var result=Hostnames.Inspect(dns,0,17,false,53,10);
            Test(result?.Answers?.Single().Site.Name=="example.com" && result.Answers[0].Expiry==70,"DNS compressed answer");
            Test(Hostnames.Inspect(dns[..30],0,17,false,53,10)==null,"truncated DNS");
            var opt=new Options();
            opt.Tables["apps"]=new TableFilter { Hidden=["Down","Cost"],Active=true,Minimum=2,Foreign=true };
            opt.Tables["sites"]=new TableFilter { Cdn=true };
            opt.Save();
            var restored=Load<Options>("settings.json");
            var filter=restored.Tables["apps"];
            Test(filter.Hidden.SetEquals(["Down","Cost"]) && restored.Tables["sites"].Hidden.Count==0,"separate column sets restored");
            Test(filter.Match(1000000,0,5,foreign:5)&&!filter.Match(999999,0,5,foreign:5)&&!filter.Match(1000000,0,0,foreign:5),"row filters restored");
            Test(!restored.Tables["sites"].Match(1,0,0)&&restored.Tables["sites"].Match(1,0,0,cdn:true),"CDN setting restored");
            new Owners().Refresh();
            Test(true, "Windows IP Helper");
            MaintenanceTests.Run(Test);
            var old=JsonSerializer.Deserialize<Options>("{\"Tables\":{\"apps\":{\"Hidden\":[\"Ru\"],\"Active\":true}}}")!;
            Test(old.Flags && !old.Compact && old.Tables["apps"].Fit && old.Tables["apps"].Hidden.Contains("Ru"),"0.10.2 preferences compatible");
            Test(TableExport.Csv("=demo")=="\"'=demo\"" && TableExport.Csv("a;\"b")=="\"a;\"\"b\"","CSV quoting and formula protection");
            var output=FileAt("view.json");
            TableExport.Write(output,true,["Name","Total"],[new() {["Name"]="Мой тест",["Total"]=5_000_000_000L}]);
            using var json=JsonDocument.Parse(File.ReadAllText(output));
            Test(json.RootElement[0].GetProperty("Total").GetInt64()==5_000_000_000L,"JSON uses exact bytes");
            using(var db=new Store())
            {
                db.Reset();
                db.Write(new(){[new(10,"RU","A")]=new(100,0),[new(20,"US","B")]=new(40,0)},new());
                Row[] hot=[new(new(20,"US","B"),new(90,0)),new(new(30,"LAN","C"),new(80,0))];
                Test(TableExport.Range(db,20,hot,10,30).SumV().Total==190,"period export excludes end and superseded checkpoint");
                Test(TableExport.Range(db,20,hot,0,long.MaxValue).SumV().Total==270,"archive includes LAN exactly once");
            }
            AnalyticsTests.Run(Test);
            RewardsTests.Run(Test);
            SatireTests.Run(Test);
            VaultTests.Run(Test);
            File.WriteAllLines("tests.log", log);
            File.WriteAllText("summary.txt",$"OK · {log.Count}/{log.Count}");
            return 0;
        }
        catch (Exception e)
        {
            File.WriteAllText("summary.txt",$"Ошибка №{log.Count+1}: {e.Message}");
            log.Add(e.ToString());
            File.WriteAllLines("tests.log", log);
            return 1;
        }
    }
}


