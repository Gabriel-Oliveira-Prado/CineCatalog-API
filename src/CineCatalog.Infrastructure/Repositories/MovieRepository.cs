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
        bool isDescending)
    {
        var query = _context.Movies
            .AsNoTracking()
            .Include(movie => movie.Genres)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var normalizedSearch = search.Trim().ToLowerInvariant();
            // Ignora a pontuação de títulos compostos sem alterar o texto exibido.
            // O mesmo filtro é usado antes da importação e antes de paginar o catálogo.
            var title = string.Concat(normalizedSearch.Where(c =>
                !char.IsWhiteSpace(c) && c is not ('-' or '–' or '—' or ':' or '.')));
            var sqlServer = _context.Database.IsSqlServer();
            query = query.Where(movie =>
                (title.Length == 0
                    ? movie.Title.ToLower().Contains(normalizedSearch)
                    : (sqlServer ? EF.Functions.Collate(movie.Title, "Latin1_General_100_CI_AI") : movie.Title.ToLower())
                        .Replace(" ", "").Replace("-", "").Replace("–", "").Replace("—", "")
                        .Replace(":", "").Replace(".", "").Contains(title))
                || movie.Director.ToLower().Contains(normalizedSearch)
                || movie.Description.ToLower().Contains(normalizedSearch)
                || movie.Synopsis.ToLower().Contains(normalizedSearch));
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
        query = sortBy?.ToLowerInvariant() switch
        {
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

    public async Task<Movie?> GetByExternalCatalogIdAsync(int externalCatalogId)
    {
        return await _context.Movies
            .Include(movie => movie.Genres)
            .FirstOrDefaultAsync(movie => movie.ExternalCatalogId == externalCatalogId);
    }

    public async Task<Movie?> GetByTitleAsync(string title)
    {
        return await _context.Movies
            .Include(movie => movie.Genres)
            .FirstOrDefaultAsync(movie => movie.Title.ToLower() == title.ToLower());
    }

    public async Task AddAsync(Movie movie) => await _context.Movies.AddAsync(movie);

    public void Remove(Movie movie) => _context.Movies.Remove(movie);
}
