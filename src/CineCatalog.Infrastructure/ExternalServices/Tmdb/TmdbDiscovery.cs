using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Infrastructure.ExternalServices.Tmdb.Contracts;

namespace CineCatalog_API.Infrastructure.ExternalServices.Tmdb;

public sealed partial class TmdbClient
{
    private string WatchRegion => string.IsNullOrWhiteSpace(_settings.WatchRegion) ? "BR" : _settings.WatchRegion.ToUpperInvariant();

    // Sugestões usam só a primeira página. Nenhuma ficha ou imagem é importada ao digitar.
    public async Task<IReadOnlyList<ExternalMovieReference>> SuggestAsync(string query, CancellationToken ct)
    {
        var response = await DiscoveryAsync<TmdbSearchResponse>("search/movie", new() { ["query"] = query }, ct);
        return ToReferences(response?.Results);
    }

    public async Task<FilmSeries?> GetSeriesAsync(int id, CancellationToken ct)
    {
        var movie = await DiscoveryAsync<TmdbMovieDetails>($"movie/{id}", new(), ct);
        if (movie?.Series is not { Id: > 0 } series) return null;
        var collection = await DiscoveryAsync<TmdbSeries>($"collection/{series.Id}", new(), ct);
        if (collection is null) return null;
        var parts = ToReferences(collection.Parts.Where(p => p.Id > 0 && !string.IsNullOrWhiteSpace(p.Title))
            .DistinctBy(p => p.Id).OrderBy(p => string.IsNullOrWhiteSpace(p.ReleaseDate))
            .ThenBy(p => p.ReleaseDate, StringComparer.Ordinal).ThenBy(p => p.Id));
        return new FilmSeries(collection.Name, parts);
    }

    public async Task<IReadOnlyList<ExternalMovieReference>> SimilarAsync(int id, CancellationToken ct)
    {
        var response = await DiscoveryAsync<TmdbSearchResponse>($"movie/{id}/similar", new(), ct);
        return ToReferences(response?.Results).Where(m => m.Id != id && m.PosterUrl != null)
            .DistinctBy(m => m.Id).OrderByDescending(m => m.Popularity).Take(12).ToList();
    }

    public async Task<IReadOnlyList<Platform>> GetPlatformsAsync(CancellationToken ct)
    {
        var list = await DiscoveryAsync<TmdbPlatforms>("watch/providers/movie", new() { ["watch_region"] = WatchRegion }, ct);
        return list?.Results.Where(p => p.ProviderId > 0 && !string.IsNullOrWhiteSpace(p.ProviderName))
            .DistinctBy(p => p.ProviderId).Select(p => new Platform(p.ProviderId, p.ProviderName))
            .OrderBy(p => p.Name).ToArray() ?? [];
    }

    public async Task<IReadOnlyList<ExternalMovieReference>> DiscoverAsync(int platform, CancellationToken ct)
    {
        var response = await DiscoveryAsync<TmdbSearchResponse>("discover/movie", new()
        {
            ["watch_region"] = WatchRegion, ["with_watch_providers"] = platform.ToString(),
            ["sort_by"] = "popularity.desc"
        }, ct);
        return ToReferences(response?.Results);
    }

    private async Task<T?> DiscoveryAsync<T>(string path, Dictionary<string, string> parameters, CancellationToken ct)
    {
        parameters["language"] = "pt-BR";
        try
        {
            return await GetJsonAsync<T>(BuildUrl(path, parameters), ct)
                ?? throw new ExternalCatalogUnavailableException("O catálogo externo está temporariamente indisponível.");
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && IsExternalApiFailure(ex))
        {
            throw new ExternalCatalogUnavailableException("Não foi possível consultar o catálogo agora.", ex);
        }
    }
}
