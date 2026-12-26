using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Interfaces;
using CineCatalog_API.Application.Mappings;
using CineCatalog_API.Application.Models;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;

namespace CineCatalog_API.Application.Services;

/// <summary>Combina o catálogo local com as referências externas sem expor detalhes do provedor ao HTTP.</summary>
public sealed class MovieDiscoveryService(
    IMovieRepository movies,
    IExternalMovieCatalog catalog,
    IMovieCatalogSyncService sync,
    ICatalogCache cache)
{
    private const int SuggestionLimit = 6;

    public async Task<MoviePreview[]> SuggestAsync(string query, CancellationToken ct)
    {
        var term = query.Trim();
        var key = MovieSearch.TitleKey(term);
        if (key.Length < 2) return [];

        var (local, _) = await movies.GetFilteredAndPaginatedAsync(term, null, null, null, null, null,
            pageNumber: 1, pageSize: SuggestionLimit, sortBy: "relevance", isDescending: false);
        var remote = await ExternalSuggestionsAsync(term, ct);

        // Quando o filme já existe, o link deve apontar para seu ID local e não importar outra cópia.
        var known = local.Where(m => m.ExternalCatalogId.HasValue)
            .DistinctBy(m => m.ExternalCatalogId).ToDictionary(m => m.ExternalCatalogId!.Value);
        var ranked = remote.DistinctBy(m => m.Id)
            .Select(m => (Movie: m, Score: MovieSearch.Score(m, key)))
            .Where(p => p.Score > 0)
            .OrderByDescending(p => p.Score)
            .Select(p => known.TryGetValue(p.Movie.Id, out var movie) ? Local(movie) : External(p.Movie));
        var localHits = local.OrderByDescending(m => MovieSearch.TitleKey(m.Title).Contains(key)).Select(Local);

        return ranked.Concat(localHits).DistinctBy(m => m.Id)
            .OrderByDescending(m => MovieSearch.TitleKey(m.Title) == key).Take(SuggestionLimit).ToArray();
    }

    private async Task<IReadOnlyList<ExternalMovieReference>> ExternalSuggestionsAsync(string term, CancellationToken ct)
    {
        try
        {
            return await cache.ReadAsync(("suggestions", term.ToLowerInvariant()), TimeSpan.FromMinutes(3),
                () => catalog.SuggestAsync(term, ct), ct, local: false);
        }
        catch (ExternalCatalogUnavailableException)
        {
            // A busca local funciona mesmo sem o catálogo externo.
            return [];
        }
    }

    public async Task<ResolvedMovie> ResolveAsync(int externalId, CancellationToken ct)
    {
        var id = await cache.ReadAsync(("external", externalId), TimeSpan.FromMinutes(2),
            () => sync.ResolveAsync(externalId), ct);
        return new(id);
    }

    public async Task<MovieCollection?> CollectionAsync(Guid id, CancellationToken ct)
    {
        var movie = await RequiredMovieAsync(id);
        if (movie.ExternalCatalogId is not int external) return null;

        var series = await cache.ReadAsync(("collection", external), TimeSpan.FromHours(6),
            () => catalog.GetSeriesAsync(external, ct), ct, local: false);
        if (series is null || series.Parts.Count < 2) return null;
        return new(series.Name, series.Parts.Select(m => External(m, external)).ToArray());
    }

    public async Task<SimilarMovies> SimilarAsync(Guid id, CancellationToken ct)
    {
        var movie = await RequiredMovieAsync(id);
        if (movie.ExternalCatalogId is int external)
        {
            try
            {
                var related = await cache.ReadAsync(("similar", external), TimeSpan.FromHours(6),
                    async () => (await catalog.SimilarAsync(external, ct)).ToArray(), ct, local: false);
                if (related.Length > 0) return new(related.Select(m => External(m)).ToArray());
            }
            catch (ExternalCatalogUnavailableException)
            {
                // Sem sugestões externas, o repositório seleciona filmes do acervo local.
            }
        }

        return new((await movies.SimilarAsync(id, ct)).Select(Local).ToArray());
    }

    public Task<IReadOnlyList<Platform>> PlatformsAsync(CancellationToken ct) =>
        cache.ReadAsync("streaming-providers", TimeSpan.FromHours(12),
            () => catalog.GetPlatformsAsync(ct), ct, local: false);

    // Recomendações são pessoais: não passam pelo cache de dados compartilhados.
    public async Task<MovieResponse[]> RecommendationsAsync(Guid userId, CancellationToken ct) =>
        (await movies.RecommendAsync(userId, ct)).Select(EntityMapper.ToResponse).ToArray();

    private async Task<Movie> RequiredMovieAsync(Guid id) =>
        await movies.GetByIdAsync(id) ?? throw new NotFoundException("Filme não encontrado.");

    private static MoviePreview Local(Movie movie) =>
        new(movie.Id.ToString(), movie.Title, movie.ImageUrl, movie.ReleaseYear);

    private static MoviePreview External(ExternalMovieReference item, int? current = null) =>
        new($"external-{item.Id}", item.Title, item.PosterUrl,
            DateOnly.TryParse(item.ReleaseDate, out var date) ? date.Year : 0, item.Id == current);
}
