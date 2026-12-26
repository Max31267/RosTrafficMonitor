namespace RTN;
static class Program {
 [STAThread] public static int Main(string[] args){
 if(args.Contains("--test"))return Tests.Run();
 using var mutex=new Mutex(true,@"Local\RosTrafficMonitor.Main",out bool first);
 if(!first)return 0;
 Directory.CreateDirectory(Home);
 return 0;
 }
}
