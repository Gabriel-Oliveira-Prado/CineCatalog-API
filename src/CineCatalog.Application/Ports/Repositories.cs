using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.DTOs.Pagination;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Domain.ValueObjects;

namespace CineCatalog_API.Application.Ports;

public interface IMovieRepository
{
    Task<Movie?> GetByIdAsync(Guid id);
    Task<Movie?> GetByIdWithDetailsAsync(Guid id);
    Task<Movie?> ForReviewAsync(Guid id, Guid actor, Guid? reviewId);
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

public interface IUserRepository
{
    Task<bool> IsNameTakenAsync(string name, Guid? exceptId);
    Task<User?> GetByIdAsync(Guid id);
    Task<User?> GetByEmailAsync(EmailAddress email);
    Task<User?> GetBySessionTokenHashAsync(string tokenHash);
    Task AddAsync(User user);
    void Remove(User user);
}

public interface IGenreRepository
{
    Task<Genre?> GetByIdAsync(Guid id);
    Task<Genre?> GetByNameAsync(string name);
    Task<IReadOnlyList<Genre>> GetAllAsync();
    Task<bool> IsOnlyGenreForAnyMovieAsync(Guid genreId);
    Task AddAsync(Genre genre);
    void Remove(Genre genre);
}

public interface IFavoriteRepository
{
    Task<Favorite?> GetAsync(Guid userId, Guid movieId);
    Task<IReadOnlyList<Movie>> GetUserFavoritesAsync(Guid userId);
    Task AddAsync(Favorite favorite);
    void Remove(Favorite favorite);
}

/// <summary>
/// Read-only port. Review writes are performed through the Movie aggregate root.
/// </summary>
public interface IReviewRepository
{
    Task<PagedResult<ReviewActivity>> GetActivityAsync(Guid userId, int page, int size);
    Task<IReadOnlyList<Review>> GetByUserIdAsync(Guid userId);
    Task<Dictionary<Guid, int>> RatingsAsync(Guid userId, Guid[] movieIds);
}

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
