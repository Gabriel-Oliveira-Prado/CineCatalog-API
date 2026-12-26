using CineCatalog_API.Domain.Entities;

namespace CineCatalog_API.Application.Ports;

/// <summary>Carrega o filme e, para alterações de nota, apenas a avaliação envolvida na operação.</summary>
public interface IMovieRepository
{
    Task<Movie?> GetByIdAsync(Guid id);
    Task<Movie?> GetByIdWithDetailsAsync(Guid id);
    Task<Movie?> ForReviewAsync(Guid id, Guid actor, Guid? reviewId);
    /// <summary>Próximo lote de filmes do titular, com a avaliação a remover em cada agregado.</summary>
    Task<IReadOnlyList<Movie>> ReviewedByAsync(Guid userId, Guid? afterMovieId, int size);
    Task<(IReadOnlyList<Movie> Movies, int TotalCount)> GetFilteredAndPaginatedAsync(
        string? search,
        string? genre,
        string? director,
        int? releaseYear,
        double? minRating,
        int? minDuration,
        int pageNumber,
        int pageSize,
        string? sortBy,
        bool isDescending,
        int[]? highlights = null,
        int? providerId = null, int? grade = null);
    Task<IReadOnlyList<Movie>> GetImportCandidatesAsync(IReadOnlyList<ExternalMovieReference> references);
    Task<IReadOnlyList<Movie>> RecommendAsync(Guid userId, CancellationToken ct);
    Task<IReadOnlyList<Movie>> SimilarAsync(Guid film, CancellationToken ct);
    Task AddAsync(Movie movie);
    void Remove(Movie movie);
}
