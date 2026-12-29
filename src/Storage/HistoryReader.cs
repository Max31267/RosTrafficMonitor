namespace RTN;

readonly record struct Request(long Start, long End, Slice Group, long ChartFrom, long PreviousStart, long PreviousEnd, long ChartEnd,int Kind);
sealed record PeriodData(Row[] Rows, Row[] Chart, long Previous, Dictionary<string,long> Rates);

// Queries run on a dedicated read connection. One active request plus optional LRU.
// A new selection interrupts obsolete SQLite work, including GROUP BY.
sealed class HistoryReader : IDisposable
{
    public readonly PeriodCache Cache=new();
    public Action? Ready;
    Request? key;
    bool stored;
    CancellationTokenSource? active;
    Task<PeriodData>? pending;
    public string Error { get; private set; } = "";

    public PeriodData? Read(Request next)
    {
        if (next != key)
        {
            Dispose();
            key = next;
            stored=false;
            if(Cache.Find(next) is {} hit){
                stored=true;
                pending=Task.FromResult(hit);
                return hit;
            }
            active = new();
            var token = active.Token;
            pending = Task.Run(() =>
            {
                token.ThrowIfCancellationRequested();
                using var db = new Store(true);
                Row[] rows = next.Start < next.End ? db.Read(next.Start, next.End, next.Group, token).ToArray() : [];
                Row[] chart = next.ChartFrom != 0 ? db.Read(next.ChartFrom, next.ChartEnd, Slice.FiveMinutes, token).ToArray() : [];
                token.ThrowIfCancellationRequested();
                long prev = next.PreviousStart < next.PreviousEnd ? db.Internet(next.PreviousStart, next.PreviousEnd) : 0;
                return new PeriodData(rows, chart, prev,db.Rates(next.Kind,next.Start,next.End,token));
            }, token);
            var callback=Ready;
            if(callback!=null)_=pending.ContinueWith(_=>{if(!token.IsCancellationRequested)callback();},TaskContinuationOptions.OnlyOnRanToCompletion);
            _ = pending.ContinueWith(t => { _ = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
        }
        if (pending!.IsFaulted)
        {
            Error = "SQLite · " + pending.Exception!.GetBaseException().GetType().Name;
            Dispose();
            return null;
        }
        if (!pending.IsCompletedSuccessfully) return null;
        Error = "";
        if(!stored){Cache.Keep(next,pending.Result);stored=true;}
        return pending.Result;
    }

    public void Dispose()
    {
        key = null;
        active?.Cancel();
        active?.Dispose();
        active = null;
        pending = null;
    }
}
