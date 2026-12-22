namespace CineCatalog_API.Application.Ports;

/// <summary>Ficha normalizada pelo adaptador externo antes da importação do filme.</summary>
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
