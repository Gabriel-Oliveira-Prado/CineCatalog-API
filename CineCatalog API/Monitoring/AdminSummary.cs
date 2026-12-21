using CineCatalog_API.Application.Ports;
using Microsoft.Extensions.Caching.Memory;

namespace CineCatalog_API.Monitoring;

// Só agrega contadores. Não guarda entidades, sessões ou o repositório de escopo da requisição.
public sealed class AdminSummary(IMemoryCache cache) : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    public async Task<AdminOverview> ReadAsync(IModeration service, CancellationToken ct)
    {
        if (cache.TryGetValue(this, out AdminOverview? result)) return result!;
        await _gate.WaitAsync(ct);
        try
        {
            if (cache.TryGetValue(this, out result)) return result!;
            return cache.Set(this, await service.OverviewAsync(ct), TimeSpan.FromSeconds(30));
        }
        finally { _gate.Release(); }
    }
    public void Dispose() => _gate.Dispose();
}
