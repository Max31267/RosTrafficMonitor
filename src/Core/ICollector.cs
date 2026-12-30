namespace RTN;

// Read-only snapshots plus the small set of commands used by the desktop.
// The UI never opens an adapter, a writable ledger or a second MMDB reader.
interface ICollector
{
    Snapshot Current {get;}
    Network Net {get;}
    SiteMeter Sites {get;}
    int CacheGeneration {get;}
    int QueueDepth {get;}
    string GeoDate {get;}
    string GeoError {get;}
    string Error {get;}
    string WriteError {get;}
    string OwnerError {get;}
    string ArchiveError {get;}
    void Pause(bool pause);
    void Restart();
    void Reset(bool clearSites=true);
    void Flush();
    void ClearSites();
    void SiteMode(bool record);
    SiteHistory.Result ReadSites(long from,long until,bool sessionOnly,string? detail=null,CancellationToken cancel=default);
    double[] SiteSeries(string name);
    (long Cut,Row[] Rows) Window();
    bool TryWindow(out (long Cut,Row[] Rows) window);
    void MergeRates(Dictionary<string,long> dest,int kind,long start,long end);
    Task InstallGeo(string? path,CancellationToken token);
}

sealed partial class Engine : ICollector
{
    Snapshot ICollector.Current=>Current;
    Network ICollector.Net=>Net;
    SiteMeter ICollector.Sites=>Sites;
    int ICollector.CacheGeneration=>CacheGeneration;
    int ICollector.QueueDepth=>Net.Queue.Reader.Count;
    string ICollector.GeoDate=>Geo.Date;
    string ICollector.GeoError=>Geo.Error;
    string ICollector.Error=>Error;
    string ICollector.WriteError=>WriteError;
    string ICollector.OwnerError=>OwnerError;
    string ICollector.ArchiveError=>ArchiveError;
    void ICollector.Flush()=>Flush();
    Task ICollector.InstallGeo(string? path,CancellationToken token)=>Geo.Install(path,token);
}
