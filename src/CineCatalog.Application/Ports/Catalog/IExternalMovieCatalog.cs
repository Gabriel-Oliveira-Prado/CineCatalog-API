namespace CineCatalog_API.Application.Ports;

/// <summary>Permite descobrir e importar filmes sem que a aplicação conheça HTTP ou o formato do provedor.</summary>
public interface IExternalMovieCatalog
{
    Task<IReadOnlyList<ExternalMovieReference>> SuggestAsync(string query, CancellationToken ct);
    Task<FilmSeries?> GetSeriesAsync(int id, CancellationToken ct);
    Task<IReadOnlyList<ExternalMovieReference>> SimilarAsync(int id, CancellationToken ct);
    Task<IReadOnlyList<Platform>> GetPlatformsAsync(CancellationToken ct);
    Task<IReadOnlyList<ExternalMovieReference>> DiscoverAsync(int platform, CancellationToken ct);
    Task<IReadOnlyList<CastCredit>> GetCastAsync(int id) => Task.FromResult<IReadOnlyList<CastCredit>>([]);
    async Task<FilmCredits> GetFilmCreditsAsync(int id) => new(await GetCastAsync(id), []);
    Task<IReadOnlyList<ExternalMovieReference>> SearchAsync(string query);
    Task<IReadOnlyList<ExternalMovieReference>> GetTrendingAsync();
    Task<ExternalMovieDetails?> GetDetailsAsync(int externalMovieId);
    Task<ExternalStreamingAvailability?> GetStreamingAvailabilityAsync(int externalMovieId, string movieTitle);
}
