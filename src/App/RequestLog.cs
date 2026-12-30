using System.Net.Http;
namespace RTN;

// Process-local only. Never retain URLs, redirected query strings or response bodies.
sealed class RequestLog(string purpose) : DelegatingHandler(new HttpClientHandler())
{
    static readonly Queue<string> recent=new();
    public static string Summary()
    {
        lock(recent)return recent.Count==0?"В этом запуске запросов не было.":string.Join("\n",recent.Reverse());
    }
    public static void Clear(){lock(recent)recent.Clear();}
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage message,CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        string status="Прервано";
        var at=DateTime.Now;
        try
        {
            var result=await base.SendAsync(message,cancel).ConfigureAwait(false);
            status=$"HTTP {(int)result.StatusCode} · "+(result.Content.Headers.ContentLength is long n?$"{n:N0} Б":"размер не указан");
            return result;
        }
        finally
        {
            lock(recent)
            {
                if(recent.Count>=20)recent.Dequeue();
                recent.Enqueue($"{at:dd.MM HH:mm:ss} · {message.RequestUri?.Host} · {purpose} · {status}");
            }
        }
    }
}
