using CineCatalog_API.Domain.Exceptions;

namespace CineCatalog_API.Domain.ValueObjects;

public sealed record MovieMetadata
{
    private MovieMetadata(
        string title,
        string description,
        string synopsis,
        string director,
        string cast,
        int releaseYear,
        int durationMinutes,
        string rating,
        string imageUrl,
        string? backdropUrl,
        string trailerUrl)
    {
        Title = title;
        Description = description;
        Synopsis = synopsis;
        Director = director;
        Cast = cast;
        ReleaseYear = releaseYear;
        DurationMinutes = durationMinutes;
        Rating = rating;
        ImageUrl = imageUrl;
        BackdropUrl = backdropUrl;
        TrailerUrl = trailerUrl;
    }

    public string Title { get; }
    public string Description { get; }
    public string Synopsis { get; }
    public string Director { get; }
    public string Cast { get; }
    public int ReleaseYear { get; }
    public int DurationMinutes { get; }
    public string Rating { get; }
    public string ImageUrl { get; }
    public string? BackdropUrl { get; }
    public string TrailerUrl { get; }

    public static MovieMetadata ForManual(
        string title,
        string description,
        string synopsis,
        string director,
        string cast,
        int releaseYear,
        int durationMinutes,
        string rating,
        string imageUrl,
        string? backdropUrl,
        string trailerUrl,
        int currentYear)
    {
        if (releaseYear < 1888 || releaseYear > currentYear + 5)
        {
            throw new DomainValidationException($"O ano de lançamento deve estar entre 1888 e {currentYear + 5}.");
        }

        if (durationMinutes <= 0)
        {
            throw new DomainValidationException("A duração do filme deve ser maior que 0 minutos.");
        }

        return Create(title, description, synopsis, director, cast, releaseYear, durationMinutes,
            rating, imageUrl, backdropUrl, trailerUrl, requireArtwork: true);
    }

    public static MovieMetadata ForExternal(
        string title,
        string description,
        string synopsis,
        string director,
        string cast,
        int releaseYear,
        int durationMinutes,
        string rating,
        string imageUrl,
        string? backdropUrl,
        string trailerUrl)
    {
        if (releaseYear < 0 || durationMinutes < 0)
        {
            throw new DomainValidationException("Ano e duração externos não podem ser negativos.");
        }

        return Create(title, description, synopsis, director, cast, releaseYear, durationMinutes,
            rating, imageUrl, backdropUrl, trailerUrl, requireArtwork: false);
    }

    private static MovieMetadata Create(
        string title,
        string description,
        string synopsis,
        string director,
        string cast,
        int releaseYear,
        int durationMinutes,
        string rating,
        string imageUrl,
        string? backdropUrl,
        string trailerUrl,
        bool requireArtwork)
    {
        var normalizedTitle = Required(title, 200, "O título do filme é obrigatório.");
        var normalizedSynopsis = Required(synopsis, 4000, "A sinopse é obrigatória.");
        var normalizedDirector = Required(director, 2000, "O diretor é obrigatório.");
        var normalizedCast = Required(cast, 2000, "O elenco é obrigatório.");
        var normalizedRating = Required(rating, 20, "A classificação indicativa é obrigatória.");
        var normalizedDescription = Optional(description, 1000);
        var normalizedImageUrl = NormalizeUrl(imageUrl, 500, required: requireArtwork, "pôster");
        var normalizedBackdropUrl = NormalizeUrl(backdropUrl, 1000, required: false, "backdrop");
        var normalizedTrailerUrl = NormalizeUrl(trailerUrl, 500, required: false, "trailer") ?? string.Empty;

        return new MovieMetadata(
            normalizedTitle,
            normalizedDescription,
            normalizedSynopsis,
            normalizedDirector,
            normalizedCast,
            releaseYear,
            durationMinutes,
            normalizedRating,
            normalizedImageUrl ?? string.Empty,
            normalizedBackdropUrl,
            normalizedTrailerUrl);
    }

    private static string Required(string? value, int maxLength, string message)
    {
        var normalized = value?.Trim() ?? string.Empty;
        if (normalized.Length == 0)
        {
            throw new DomainValidationException(message);
        }

        if (normalized.Length > maxLength)
        {
            throw new DomainValidationException($"O valor não pode exceder {maxLength} caracteres.");
        }

        return normalized;
    }

    private static string Optional(string? value, int maxLength)
    {
        var normalized = value?.Trim() ?? string.Empty;
        if (normalized.Length > maxLength)
        {
            throw new DomainValidationException($"O valor não pode exceder {maxLength} caracteres.");
        }

        return normalized;
    }

    private static string? NormalizeUrl(string? value, int maxLength, bool required, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            if (required)
            {
                throw new DomainValidationException($"A URL do {fieldName} é obrigatória.");
            }

            return null;
        }

        var normalized = value.Trim();
        if (normalized.Length > maxLength
            || !Uri.TryCreate(normalized, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new DomainValidationException($"A URL do {fieldName} deve ser um link HTTP/HTTPS válido.");
        }

        return normalized;
    }
}
