namespace CineCatalog_API.Application.Ports;

public sealed record ExternalMovieReference(
    int Id,
    string Title,
    string? PosterUrl,
    double Popularity = 0,
    int VoteCount = 0,
    string? OriginalTitle = null);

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
    IReadOnlyList<string> Genres);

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

public interface IExternalMovieCatalog
{
    Task<IReadOnlyList<CastCredit>> GetCastAsync(int id) => Task.FromResult<IReadOnlyList<CastCredit>>([]);
    Task<IReadOnlyList<ExternalMovieReference>> SearchAsync(string query);
    Task<IReadOnlyList<ExternalMovieReference>> GetTrendingAsync();
    Task<ExternalMovieDetails?> GetDetailsAsync(int externalMovieId);
    Task<ExternalStreamingAvailability?> GetStreamingAvailabilityAsync(int externalMovieId, string movieTitle);
}
