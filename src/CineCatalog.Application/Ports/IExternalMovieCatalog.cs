namespace CineCatalog_API.Application.Ports;

public sealed record ExternalMovieReference(
    int Id,
    string Title,
    string? PosterUrl,
    double Popularity = 0,
    int VoteCount = 0,
    string? OriginalTitle = null,
    string? ReleaseDate = null);

public record FilmSeries(string Name, IReadOnlyList<ExternalMovieReference> Parts);
public record Platform(int Id, string Name);

public sealed record ExternalMovieDetails(
    int Id,
    string Title,
    int ReleaseYear,
    int DurationMinutes,
    string PosterUrl,
    string? BackdropUrl,
    string TrailerUrl,
    string Director,
    string Cast,
    string Description,
    string Synopsis,
    string Certification,
    IReadOnlyList<string> Genres,
    IReadOnlyList<ExternalStreamingOffer>? Offers = null,
    double Popularity = 0);

public sealed record ExternalStreamingOffer(
    int ProviderId,
    string Name,
    string Availability,
    string? Link,
    string? LogoPath);

public sealed record ExternalStreamingAvailability(
    string Region,
    string? Link,
    IReadOnlyList<ExternalStreamingOffer> Offers);

public record CastCredit(string Name,string? Character,string? PhotoUrl);

public record FilmCredits(IReadOnlyList<CastCredit> Cast, IReadOnlyList<string> Directors);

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
