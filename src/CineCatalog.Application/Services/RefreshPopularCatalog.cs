using CineCatalog_API.Application.Interfaces;
using CineCatalog_API.Application.Ports;

namespace CineCatalog_API.Application.Services;

// A leitura da página inicial nunca espera pela importação do provedor.
public sealed class RefreshPopularCatalog(IMovieCatalogSyncService sync, IPopularCatalog ranking, IClock clock)
{
    public async Task RunAsync(CancellationToken ct)
    {
        var movies = await sync.GetTrendingMoviesAsync();
        ct.ThrowIfCancellationRequested();
        if (movies.Count == 0) return;
        await ranking.PublishAsync(movies.Select(x => x.Id).Distinct().ToList(), clock.UtcNow, ct);
    }
}
