using System.Diagnostics;

namespace CineCatalog_API.Monitoring;

// Amostra circular por processo. Usamos apenas modelos de rota, nunca o caminho ou dados de entrada.
public sealed class RequestStats
{
    private readonly object _lock = new();
    private readonly int[] _samples = new int[4096];
    private readonly (long Second,int Count)[] _minutes = new (long,int)[60];
    private readonly Dictionary<(int,string),Incident> _issues = new();
    private long _total, _ms, _errors, _limited;
    public record Incident(int Code,string Route,int Count,DateTime Last,string? TraceId,bool Resolved);

    public async Task Observe(HttpContext context, RequestDelegate next)
    {
        var start = Stopwatch.GetTimestamp();
        try { await next(context); }
        finally
        {
            var status = context.Response.StatusCode;
            var route = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "Sem rota";
            var elapsed = (int)Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            Record(status,route,elapsed,Activity.Current?.TraceId.ToString());
        }
    }

    public void Record(int status,string route,int ms,string? trace)
    {
        var now = DateTimeOffset.UtcNow;
        var sec = now.ToUnixTimeSeconds();
        lock (_lock)
        {
            _samples[_total++ % _samples.Length] = ms;
            _ms += ms;
            ref var bucket = ref _minutes[sec % 60];
            bucket = (sec, bucket.Second == sec ? bucket.Count + 1 : 1);
            if (status == 429) _limited++;
            if (status < 500) return;
            _errors++;
            _issues.TryGetValue((status,route),out var issue);
            if (issue == null && _issues.Count >= 100)
                _issues.Remove(_issues.MinBy(pair => pair.Value.Last).Key);
            _issues[(status,route)] = new(status,route,(issue?.Count ?? 0)+1,now.UtcDateTime,trace,false);
        }
    }

    public Incident[] Errors()
    {
        lock (_lock) return _issues.Values.OrderBy(e => e.Resolved).ThenByDescending(e => e.Last).ToArray();
    }

    public bool Resolve(int code,string route)
    {
        lock (_lock)
        {
            if (!_issues.TryGetValue((code,route),out var error)) return false;
            _issues[(code,route)] = error with { Resolved = true };
            return true;
        }
    }

    public object Snapshot()
    {
        lock (_lock)
        {
            var durations = _samples.Take((int)Math.Min(_total,_samples.Length)).Order().ToArray();
            int Percentile(double p) => durations.Length == 0 ? 0 : durations[(int)Math.Ceiling(p*durations.Length)-1];
            var min = DateTimeOffset.UtcNow.ToUnixTimeSeconds()-60;
            return new { total=_total, meanMs=_ms/Math.Max(1,_total), errors=_errors, limited=_limited,
                p95=Percentile(.95), p99=Percentile(.99), rpm=_minutes.Where(b=>b.Second>min).Sum(b=>b.Count) };
        }
    }
}
