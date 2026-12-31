namespace RTN;

sealed record TimelineDelta(Sample[] Samples,Dictionary<long,long[]> Peaks,Dictionary<long,long> Coverage);
sealed record ViewLocation(int Page,int Period,DateTime From,DateTime To,int Tab,int CalendarUnit,DateTime CalendarDate);
sealed record Command(string Op,long From=0,long Until=0,string? Name=null,bool Flag=false,int Kind=0,ViewLocation? View=null);
sealed record SiteReply(bool Pending,SiteHistory.Result? Result);
sealed record WindowRows(long Cut,Row[] Rows);
sealed record CoreUpdate(long Time,long Session,long Streak,long Revision,long FastDown,long FastTotal,
    Row[] Live,Row[] Intervals,Totals Totals,TimelineDelta Delta,int Generation,bool Full,
    bool Paused,bool Active,string Status,string Fault,long Lost,long LostBytes,long Dropped,long Seen,long WindowsBytes,
    int QueueDepth,string GeoDate,string GeoError,string Error,string WriteError,string OwnerError,string ArchiveError,
    SiteMeter.Item[] Speeds,long WorkingSet,string Requests);

// The only endpoints are anonymous, inherited standard streams of our own child.
// A single request can be outstanding. Neither packets nor history tables are streamed.
sealed class CollectorLink(Stream input,Stream output)
{
    const int MaxFrame=64*1024*1024;
    // Keep computed values off the wire, but explicitly carry both read-only fields of a past day.
    sealed class PastDayConverter : System.Text.Json.Serialization.JsonConverter<KeyValuePair<DateTime,DayTotals>>
    {
        readonly record struct Day(DateTime Key,DayTotals Value);
        public override KeyValuePair<DateTime,DayTotals> Read(ref Utf8JsonReader reader,Type type,JsonSerializerOptions options)
        {
            var day=JsonSerializer.Deserialize<Day>(ref reader,options);
            return new(day.Key,day.Value);
        }
        public override void Write(Utf8JsonWriter writer,KeyValuePair<DateTime,DayTotals> day,JsonSerializerOptions options)
            =>JsonSerializer.Serialize(writer,new Day(day.Key,day.Value),options);
    }
    static readonly JsonSerializerOptions Json=new(){IgnoreReadOnlyProperties=true,Converters={new PastDayConverter()}};
    readonly Lock serial=new();
    void Write(object value,byte? status=null)
    {
        byte[] bytes=JsonSerializer.SerializeToUtf8Bytes(value,value.GetType(),Json);
        if(bytes.Length>MaxFrame)throw new InvalidDataException("Слишком большой ответ сборщика");
        if(status is byte code)output.WriteByte(code);
        output.Write(BitConverter.GetBytes(bytes.Length));
        output.Write(bytes);
        output.Flush();
    }
    public T Read<T>()
    {
        Span<byte> size=stackalloc byte[4];
        input.ReadExactly(size);
        int n=BitConverter.ToInt32(size);
        if(n<=0 || n>MaxFrame)throw new InvalidDataException("Неверный размер сообщения");
        byte[] data=System.Buffers.ArrayPool<byte>.Shared.Rent(n);
        try
        {
            input.ReadExactly(data.AsSpan(0,n));
            return JsonSerializer.Deserialize<T>(data.AsSpan(0,n),Json)??throw new InvalidDataException();
        }
        finally{System.Buffers.ArrayPool<byte>.Shared.Return(data,true);}
    }
    public T Ask<T>(Command request)
    {
        lock(serial)
        {
            Write(request);
            int code=input.ReadByte();
            if(code!=0)
            {
                if(code<0)throw new EndOfStreamException();
                throw new IOException(Read<string>());
            }
            return Read<T>();
        }
    }
    public void Serve(Func<Command,object> execute)
    {
        while(true)
        {
            Command request;
            try{request=Read<Command>();}
            catch(EndOfStreamException){return;}
            object result;
            try{result=execute(request);}
            catch(Exception e){Write(e.Message,1);continue;}
            try{Write(result,0);}
            catch(Exception e) when(e is InvalidDataException or JsonException or NotSupportedException)
            {
                // A failed serialization has not written a success marker.
                Write(e.Message,1);
            }
        }
    }
}

sealed partial class Engine
{
    internal void ApplySettings(Options next)
    {
        if(options.Offline!=next.Offline)options.SetOffline(next.Offline);
        options.Configured=next.Configured;
        options.AutoGeo=next.AutoGeo;
        options.Keep=next.Keep;
        options.SiteKeep=next.SiteKeep;
        options.RecordTraffic=next.RecordTraffic;
        options.Ids=next.Ids;
        options.Humor=next.Humor;
        options.Events=next.Events;
        options.Satire=next.Satire;
    }

    internal CoreUpdate UpdateForWindow(Command cmd)
    {
        var s=Current;
        bool full=cmd.From==0 || cmd.Kind!=CacheGeneration || Local(cmd.From).Date!=Local(s.Time).Date;
        var totals=full?s.Totals:s.Totals with{Past=[],PastCoverage=[]};
        Sites.SpeedOnly=true;
        Sites.Visible=cmd.Flag;
        return new(s.Time,s.Session,s.Streak,s.Revision,s.FastDown,s.FastTotal,s.Live,s.Intervals,totals,
            s.Line.Delta(full?0:cmd.From,s.Session),CacheGeneration,full,Net.Paused,Net.Active,Net.Status,Net.Fault,
            Net.Lost,Net.LostBytes,Net.Dropped,Net.Seen,Net.WindowsBytes,Net.Queue.Reader.Count,Geo.Date,Geo.Error,
            Error,WriteError,OwnerError,ArchiveError,cmd.Flag?Sites.Items:[],
            Environment.WorkingSet,RequestLog.Summary());
    }
}

sealed class WindowCollector : ICollector
{
    readonly CollectorLink link;
    readonly Options options;
    public Snapshot Current {get;private set;}=Snapshot.Empty;
    public Network Net {get;}=new();
    public SiteMeter Sites {get;}=new();
    public int CacheGeneration {get;private set;}=-1;
    public int QueueDepth {get;private set;}
    public string GeoDate {get;private set;}="—";
    public string GeoError {get;private set;}="";
    public string Error {get;private set;}="";
    public string WriteError {get;private set;}="";
    public string OwnerError {get;private set;}="";
    public string ArchiveError {get;private set;}="";
    public string Requests {get;private set;}="";
    public long WorkingSet {get;private set;}
    public WindowCollector(CollectorLink pipe,Options o)
    {
        link=pipe;options=o;
        o.Saved=()=>link.Ask<bool>(new("settings"));
        Poll();
    }
    public void Poll()
    {
        var old=Current;
        var data=link.Ask<CoreUpdate>(new("poll",CacheGeneration<0?0:old.Time,Flag:Sites.Visible,Kind:CacheGeneration));
        var line=data.Full?new Timeline(new(),new()):old.Line;
        line.Apply(data.Delta);
        var totals=data.Full?data.Totals:data.Totals with{Past=old.Totals.Past,PastCoverage=old.Totals.PastCoverage};
        Current=new(data.Time,data.Live,data.Streak,data.Session,totals,line,data.FastDown,data.FastTotal,data.Revision){Intervals=data.Intervals};
        Net.Paused=data.Paused;Net.Active=data.Active;Net.Status=data.Status;Net.Fault=data.Fault;
        Net.Lost=data.Lost;Net.LostBytes=data.LostBytes;Net.Dropped=data.Dropped;Net.Seen=data.Seen;Net.WindowsBytes=data.WindowsBytes;
        CacheGeneration=data.Generation;QueueDepth=data.QueueDepth;GeoDate=data.GeoDate;GeoError=data.GeoError;
        Error=data.Error;WriteError=data.WriteError;OwnerError=data.OwnerError;ArchiveError=data.ArchiveError;
        Sites.Items=data.Speeds;WorkingSet=data.WorkingSet;Requests=data.Requests;
    }
    internal ViewLocation? LastView {get;set;}
    public void Handoff(NotificationProgress state,ViewLocation view)=>link.Ask<bool>(new("returnState",Name:state.Partner,Flag:state.First,Kind:state.Activity,View:view));
    public void ClearRequests()=>link.Ask<bool>(new("clearRequests"));
    public void Pause(bool pause){options.Save();link.Ask<bool>(new("pause",Flag:pause));Poll();}
    public void Restart(){options.Save();link.Ask<bool>(new("restart"));}
    public void Reset(bool clearSites=true){link.Ask<bool>(new("reset",Flag:clearSites));Poll();}
    public void ClearSites(){link.Ask<bool>(new("clearSites"));Poll();}
    public void SiteMode(bool record)
    {
        link.Ask<bool>(new("recordSites",Flag:record));
        options.RecordSites=record;Poll();
    }
    public void Flush()=>link.Ask<bool>(new("flush"));
    public (long Cut,Row[] Rows) Window()
    {
        var result=link.Ask<WindowRows>(new("window"));
        return (result.Cut,result.Rows);
    }
    public bool TryWindow(out (long Cut,Row[] Rows) window)
    {
        var result=link.Ask<WindowRows>(new("tryWindow"));
        window=(result.Cut,result.Rows);
        return result.Cut>=0;
    }
    public void MergeRates(Dictionary<string,long> dest,int kind,long start,long end)
    {
        foreach(var (name,rate) in link.Ask<Dictionary<string,long>>(new("rates",start,end,Kind:kind)))
            dest[name]=Math.Max(dest.GetValueOrDefault(name),rate);
    }
    public double[] SiteSeries(string name)=>link.Ask<double[]>(new("series",Name:name));
    public SiteHistory.Result ReadSites(long from,long until,bool sessionOnly,string? detail=null,CancellationToken cancel=default)
    {
        cancel.ThrowIfCancellationRequested();
        long request=link.Ask<long>(new("sites",from,until,detail,sessionOnly));
        while(!cancel.IsCancellationRequested)
        {
            var reply=link.Ask<SiteReply>(new("readSites",request));
            if(!reply.Pending)return reply.Result??throw new OperationCanceledException();
            Thread.Sleep(25);
        }
        link.Ask<bool>(new("cancelSites",request));
        throw new OperationCanceledException(cancel);
    }
    int installing;
    public bool Installing=>Volatile.Read(ref installing)!=0;
    public async Task InstallGeo(string? path,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if(Interlocked.CompareExchange(ref installing,1,0)!=0)throw new InvalidOperationException("База загружается");
        try
        {
            link.Ask<bool>(new("geo",Name:path));
            while(!link.Ask<bool>(new("geoReady")))await Task.Delay(150,token);
        }
        finally{Volatile.Write(ref installing,0);}
    }
}
