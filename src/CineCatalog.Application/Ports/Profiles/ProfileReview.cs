namespace CineCatalog_API.Application.Ports;

/// <summary>Compara a nota do autor do perfil com a média geral do catálogo.</summary>
public record ProfileReview(Guid MovieId, string MovieTitle, string ImageUrl, int ReleaseYear, int Rating, string Comment, DateTime ActivityAt, bool HasSpoiler,
    double AverageRating, int ReviewsCount);
