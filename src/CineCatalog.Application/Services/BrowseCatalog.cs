using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.DTOs.Pagination;
using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Interfaces;
using CineCatalog_API.Application.Ports;

namespace CineCatalog_API.Application.Services;

/// <summary>Coordena a sincronização da busca antes de consultar o catálogo com os filtros do visitante.</summary>
public sealed class BrowseCatalog(
    IMovieService movies,
    IMovieCatalogSyncService sync,
    IPopularCatalog popular,
    ICatalogCache cache)
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(10);

    public async Task<PagedResult<MovieResponse>> SearchAsync(
        MovieQueryParameters query, Guid? viewerId, CancellationToken ct)
    {
        int[]? highlights = null;
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var words = query.Search.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            var term = string.Join(' ', words);
            query.Search = term;
            // Somente IDs públicos são compartilhados entre contas.
            highlights = await cache.ReadAsync(("catalog-search", term.ToLowerInvariant()), RefreshInterval,
                () => sync.RefreshSearchAsync(term), ct, local: false);
        }

        if (query.ProviderId is int provider)
            await RefreshOffersAsync(provider, query.Search, highlights, ct);

        // A nota de quem consulta só é incluída após sair do cache compartilhado.
        return await movies.GetFilteredAndPaginatedAsync(query, viewerId, highlights);
    }

    private async Task RefreshOffersAsync(int provider, string? query, int[]? ids, CancellationToken ct)
    {
        var key = ("platform", provider, query?.ToLowerInvariant());
        try
        {
            await cache.ReadAsync(key, RefreshInterval, async () =>
            {
                await sync.RefreshPlatformAsync(provider, ids, ct);
                return true;
            }, ct, local: false);
        }
        catch (ExternalCatalogUnavailableException)
        {
            // A sincronização é complementar: a pesquisa ainda pode usar as ofertas locais.
        }
    }

    public Task<List<MovieResponse>> TrendingAsync(CancellationToken ct) =>
        cache.ReadAsync("popular", TimeSpan.FromMinutes(2), () => popular.ReadAsync(ct), ct);

    public Task<StreamingAvailabilityResponse> StreamingAsync(Guid id, CancellationToken ct) =>
        cache.ReadAsync(("stream", id), RefreshInterval,
            () => sync.GetStreamingAvailabilityAsync(id), ct, local: false);
}
