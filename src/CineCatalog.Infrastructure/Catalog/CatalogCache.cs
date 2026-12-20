using CineCatalog_API.Application.Ports;
using Microsoft.Extensions.Caching.Memory;

namespace CineCatalog_API.Infrastructure.Catalog;

// Uma instância por processo. Os semáforos fixos não crescem a cada termo de pesquisa.
public sealed class CatalogCache : ICatalogCache, IDisposable
{
    private readonly MemoryCache _store = new(new MemoryCacheOptions { SizeLimit = 512 });
    private readonly SemaphoreSlim[] _slots = Enumerable.Range(0, 128).Select(_ => new SemaphoreSlim(1)).ToArray();
    private long _revision, _hits, _misses, _coalesced;

    public CacheStats Stats => new(Interlocked.Read(ref _hits), Interlocked.Read(ref _misses),
        Interlocked.Read(ref _coalesced), _store.Count);

    // Uma consulta antiga que terminar depois da escrita não pode repovoar a revisão nova.
    public void Invalidate() => Interlocked.Increment(ref _revision);

    public async Task<T> ReadAsync<T>(object key, TimeSpan ttl, Func<Task<T>> load,
        CancellationToken ct = default, bool local = true)
    {
        var entry = (typeof(T), key, local ? Interlocked.Read(ref _revision) : -1);
        if (_store.TryGetValue(entry, out T? value))
        {
            Interlocked.Increment(ref _hits);
            return value!;
        }

        var slot = _slots[(uint)entry.GetHashCode() % _slots.Length];
        await slot.WaitAsync(ct);
        try
        {
            if (_store.TryGetValue(entry, out value))
            {
                Interlocked.Increment(ref _coalesced);
                return value!;
            }
            Interlocked.Increment(ref _misses);
            value = await load();
            // Uma ausência de resultados de busca pode ser temporária.
            if (!local && (value is null || value is System.Collections.ICollection { Count: 0 }))
                ttl = TimeSpan.FromSeconds(20);
            _store.Set(entry, value, new MemoryCacheEntryOptions { Size = 1, AbsoluteExpirationRelativeToNow = ttl });
            return value;
        }
        finally { slot.Release(); }
    }

    public void Dispose()
    {
        _store.Dispose();
        foreach (var slot in _slots) slot.Dispose();
    }
}
