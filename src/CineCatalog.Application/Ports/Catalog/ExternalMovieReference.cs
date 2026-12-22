namespace CineCatalog_API.Application.Ports;

/// <summary>Identidade e dados mínimos para selecionar um filme no catálogo externo.</summary>
public sealed record ExternalMovieReference(
    int Id,
    string Title,
    string? PosterUrl,
    double Popularity = 0,
    int VoteCount = 0,
    string? OriginalTitle = null,
    string? ReleaseDate = null);
