using System.Diagnostics;

namespace CineCatalog_API.Monitoring;

// Contadores por processo, sem URLs, identificadores ou corpos de requisição.
public sealed class RequestStats
{
    private long _total, _ms, _errors, _limited;
    public async Task Observe(HttpContext context, RequestDelegate next)
    {
        var start = Stopwatch.GetTimestamp();
        try { await next(context); }
        finally
        {
            Interlocked.Increment(ref _total);
            Interlocked.Add(ref _ms, (long)Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            if (context.Response.StatusCode >= 500) Interlocked.Increment(ref _errors);
            if (context.Response.StatusCode == 429) Interlocked.Increment(ref _limited);
        }
    }

    public object Snapshot()
    {
        var total = Interlocked.Read(ref _total);
        return new { total, meanMs = Interlocked.Read(ref _ms) / Math.Max(1, total),
            errors = Interlocked.Read(ref _errors), limited = Interlocked.Read(ref _limited) };
    }
}
