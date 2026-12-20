namespace CineCatalog_API.Application.Ports;

// Apenas dados públicos. Consultas locais variam com a revisão; chamadas externas usam seu próprio prazo.
public interface ICatalogCache
{
    Task<T> ReadAsync<T>(object key, TimeSpan ttl, Func<Task<T>> load,
        CancellationToken ct = default, bool local = true);
    void Invalidate();
    CacheStats Stats { get; }
}

public record CacheStats(long Hits, long Misses, long Coalesced, int Entries);
