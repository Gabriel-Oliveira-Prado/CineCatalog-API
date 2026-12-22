namespace CineCatalog_API.Application.Ports;

/// <summary>Indicadores de ocupação e aproveitamento do cache para o painel.</summary>
public record CacheStats(long Hits, long Misses, long Coalesced, int Entries,
    int Capacity, long DistributedHits, string Redis);
