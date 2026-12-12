using CineCatalog_API.Application.Models;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CineCatalog_API.Infrastructure.Repositories;

public sealed class MovieRepository : IMovieRepository
{
    private readonly CineCatalogDbContext _context;

    public MovieRepository(CineCatalogDbContext context)
    {
        _context = context;
    }

    public async Task<Movie?> GetByIdAsync(Guid id) => await _context.Movies.FindAsync(id);

    public async Task<Movie?> GetByIdWithDetailsAsync(Guid id)
    {
        return await _context.Movies
            .Include(movie => movie.Genres)
            .Include(movie => movie.Reviews)
                .ThenInclude(review => review.User)
            .FirstOrDefaultAsync(movie => movie.Id == id);
    }

    public async Task<(IReadOnlyList<Movie> Movies, int TotalCount)> GetFilteredAndPaginatedAsync(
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
        int[]? highlights = null)
    {
        var query = _context.Movies
            .AsNoTracking()
            .Include(movie => movie.Genres)
            .AsQueryable();

        var sort = sortBy?.Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(search))
        {
            if (string.IsNullOrEmpty(sort)) sort = "relevance";
            var normalizedSearch = search.Trim().ToLowerInvariant();
            var title = MovieSearch.TitleKey(normalizedSearch);
            var term = title.Length > 0 ? title : normalizedSearch;
            var sqlServer = _context.Database.IsSqlServer();
            var featuredIds = highlights ?? Array.Empty<int>();
            var hits = query.Select(movie => new
            {
                Movie = movie,
                Key = title.Length == 0 ? movie.Title.ToLower()
                    : (sqlServer ? EF.Functions.Collate(movie.Title, "Latin1_General_100_CI_AI") : movie.Title.ToLower())
                        .Replace(" ", "").Replace("-", "").Replace("–", "").Replace("—", "")
                        .Replace(":", "").Replace(".", "")
            }).Where(hit => hit.Key.Contains(term)
                || (hit.Movie.ExternalCatalogId.HasValue && featuredIds.Contains(hit.Movie.ExternalCatalogId.Value))
                || hit.Movie.Director.ToLower().Contains(normalizedSearch)
                || hit.Movie.Description.ToLower().Contains(normalizedSearch)
                || hit.Movie.Synopsis.ToLower().Contains(normalizedSearch));

            if (sort == "relevance")
            {
                // Aplica a ordem dos destaques por parâmetros SQL antes de paginar.
                // Sem provedor ainda há desempate local pelo título, ano e ID.
                var ordered = hits.OrderByDescending(hit => hit.Key == term);
                foreach (var id in featuredIds)
                    ordered = ordered.ThenByDescending(hit => hit.Movie.ExternalCatalogId == id);
                hits = ordered.ThenByDescending(hit => hit.Key.Contains(term))
                    .ThenByDescending(hit => hit.Key.StartsWith(term))
                    .ThenBy(hit => hit.Movie.ReleaseYear == 0)
                    .ThenBy(hit => hit.Key.Length)
                    .ThenBy(hit => hit.Movie.ReleaseYear)
                    .ThenBy(hit => hit.Movie.Title)
                    .ThenBy(hit => hit.Movie.Id);
            }
            query = hits.Select(hit => hit.Movie);
        }

        if (!string.IsNullOrWhiteSpace(genre))
        {
            var normalizedGenre = genre.ToLower();
            query = query.Where(movie => movie.Genres.Any(item => item.Name.ToLower() == normalizedGenre));
        }

        if (!string.IsNullOrWhiteSpace(director))
        {
            var normalizedDirector = director.ToLower();
            query = query.Where(movie => movie.Director.ToLower().Contains(normalizedDirector));
        }

        if (releaseYear.HasValue)
        {
            query = query.Where(movie => movie.ReleaseYear == releaseYear.Value);
        }

        if (minRating.HasValue)
        {
            query = query.Where(movie => movie.AverageRating >= minRating.Value);
        }

        if (minDuration.HasValue)
        {
            query = query.Where(movie => movie.DurationMinutes >= minDuration.Value);
        }

        var totalCount = await query.CountAsync();
        query = sort switch
        {
            "relevance" when !string.IsNullOrWhiteSpace(search) => query,
            "title" => isDescending
                ? query.OrderByDescending(movie => movie.Title).ThenBy(movie => movie.Id)
                : query.OrderBy(movie => movie.Title).ThenBy(movie => movie.Id),
            "releaseyear" => isDescending
                ? query.OrderByDescending(movie => movie.ReleaseYear).ThenBy(movie => movie.Id)
                : query.OrderBy(movie => movie.ReleaseYear).ThenBy(movie => movie.Id),
            "durationminutes" => isDescending
                ? query.OrderByDescending(movie => movie.DurationMinutes).ThenBy(movie => movie.Id)
                : query.OrderBy(movie => movie.DurationMinutes).ThenBy(movie => movie.Id),
            "averagerating" => isDescending
                ? query.OrderByDescending(movie => movie.AverageRating).ThenBy(movie => movie.Id)
                : query.OrderBy(movie => movie.AverageRating).ThenBy(movie => movie.Id),
            "createdat" => isDescending
                ? query.OrderByDescending(movie => movie.CreatedAt).ThenBy(movie => movie.Id)
                : query.OrderBy(movie => movie.CreatedAt).ThenBy(movie => movie.Id),
            _ => query.OrderBy(movie => movie.Title).ThenBy(movie => movie.Id)
        };

        var movies = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return (movies, totalCount);
    }

    public async Task<IReadOnlyList<Movie>> GetImportCandidatesAsync(IReadOnlyList<ExternalMovieReference> references)
    {
        var ids = references.Select(item => item.Id).ToArray();
        var titles = references.Select(item => item.Title.ToLowerInvariant()).ToArray();
        return await _context.Movies
            .Include(movie => movie.Genres)
            .Where(movie => movie.ExternalCatalogId.HasValue
                ? ids.Contains(movie.ExternalCatalogId.Value)
                : titles.Contains(movie.Title.ToLower()))
            .ToListAsync();
    }

    public async Task AddAsync(Movie movie) => await _context.Movies.AddAsync(movie);

    public void Remove(Movie movie) => _context.Movies.Remove(movie);
}
