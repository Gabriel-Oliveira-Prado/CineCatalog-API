using CineCatalog_API.Application.Models;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CineCatalog_API.Infrastructure.Repositories;

public sealed class MovieRepository : IMovieRepository
{
    private readonly CineCatalogDbContext _context;

    private readonly ICatalogIndex? _index;

    public MovieRepository(CineCatalogDbContext context, ICatalogIndex? index = null)
    {
        _context = context;
        _index = index;
    }

    public async Task<Movie?> GetByIdAsync(Guid id) => await _context.Movies.FindAsync(id);

    public async Task<IReadOnlyList<Movie>> SimilarAsync(Guid film, CancellationToken ct)
    {
        var genres = _context.Movies.Where(m => m.Id == film).SelectMany(m => m.Genres).Select(g => g.Id);
        return await _context.Movies.AsNoTracking()
            .Where(m => m.Id != film && m.Genres.Any(g => genres.Contains(g.Id)))
            .OrderByDescending(m => m.Genres.Count(g => genres.Contains(g.Id)))
            .ThenByDescending(m => m.Popularity).ThenBy(m => m.Id).Take(12).ToListAsync(ct);
    }

    public async Task<Movie?> GetByIdWithDetailsAsync(Guid id)
    {
        return await _context.Movies
            .Include(movie => movie.Genres)
            .FirstOrDefaultAsync(movie => movie.Id == id);
    }

    public Task<Movie?> ForReviewAsync(Guid id, Guid actor, Guid? reviewId) =>
        _context.Movies.Include(m => m.Reviews.Where(r =>
            reviewId.HasValue ? r.Id == reviewId : r.UserId == actor))
            .ThenInclude(r => r.User)
            .SingleOrDefaultAsync(m => m.Id == id);

    public async Task<IReadOnlyList<Movie>> ReviewedByAsync(Guid userId, Guid? afterMovieId, int size)
    {
        var reviewed = _context.Movies.Where(m => m.Reviews.Any(r => r.UserId == userId));
        if (afterMovieId is Guid cursor)
            reviewed = reviewed.Where(m => m.Id.CompareTo(cursor) > 0);

        // O índice único (UserId, MovieId) identifica uma avaliação por filme.
        // Conserva o rastreamento e a versão original do filme para a concorrência otimista.
        return await reviewed.OrderBy(m => m.Id).Take(size)
            .Include(m => m.Reviews.Where(r => r.UserId == userId))
            .ToListAsync();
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
        int[]? highlights = null,
        int? providerId = null, int? grade = null)
    {
        // StreamingPlatforms é um objeto de valor serializado. Compara o ID inteiro antes do COUNT.
        IQueryable<Movie> source = _context.Movies;
        if (providerId is int provider)
        {
            source = _context.Database.IsSqlServer()
                ? _context.Movies.FromSqlInterpolated($"""
                    SELECT m.* FROM [Movies] AS m
                    WHERE EXISTS (SELECT 1 FROM OPENJSON(CASE WHEN ISJSON(m.StreamingPlatforms)=1 THEN m.StreamingPlatforms ELSE '[]' END)
                        WITH (providerId int '$.providerId') p WHERE p.providerId = {provider})
                    """)
                : _context.Movies.FromSqlInterpolated($"""
                    SELECT m.* FROM Movies m WHERE EXISTS (SELECT 1 FROM json_each(m.StreamingPlatforms) p
                        WHERE json_extract(p.value, '$.providerId') = {provider})
                    """);
        }
        var query = source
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
            Guid[] matches = _index == null ? [] : await _index.SearchAsync(normalizedSearch, CancellationToken.None);
            var hits = query.Select(movie => new
            {
                Movie = movie,
                Key = title.Length == 0 ? movie.Title.ToLower()
                    : (sqlServer ? EF.Functions.Collate(movie.Title, "Latin1_General_100_CI_AI") : movie.Title.ToLower())
                        .Replace(" ", "").Replace("-", "").Replace("–", "").Replace("—", "")
                        .Replace(":", "").Replace(".", "")
            }).Where(hit => hit.Key.Contains(term)
                || (hit.Movie.ExternalCatalogId.HasValue && featuredIds.Contains(hit.Movie.ExternalCatalogId.Value))
                || matches.Contains(hit.Movie.Id)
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
                foreach (var matched in matches.Take(12))
                    ordered = ordered.ThenByDescending(hit => hit.Movie.Id == matched);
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

        // Faixa da letra exibida: em caso de empate a média sobe para a próxima nota.
        if (grade is int value)
            query = query.Where(movie => movie.ReviewsCount > 0 &&
                movie.AverageRating >= value - 0.5 && movie.AverageRating < value + 0.5);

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
            "popularity" => isDescending
                ? query.OrderByDescending(m => m.Popularity).ThenByDescending(m => m.ReviewsCount).ThenBy(m => m.Id)
                : query.OrderBy(m => m.Popularity).ThenBy(m => m.ReviewsCount).ThenBy(m => m.Id),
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

    public async Task<IReadOnlyList<Movie>> RecommendAsync(Guid userId, CancellationToken ct)
    {
        // Não envia preferências nem atividade da conta a serviços externos.
        var favorites = _context.Favorites.Where(f => f.UserId == userId);
        var reviews = _context.Reviews.Where(r => r.UserId == userId);
        var saved = await favorites.SelectMany(f => f.Movie.Genres.Select(g => g.Id)).ToListAsync(ct);
        var rated = await reviews.Select(r => new { r.Rating, Genres = r.Movie.Genres.Select(g => g.Id).ToList() }).ToListAsync(ct);
        var weights = saved.Select(id => (Id: id, Weight: 3))
            .Concat(rated.SelectMany(r => r.Genres.Select(id => (Id: id, Weight: r.Rating.Value - 3))))
            .GroupBy(pair => pair.Id).ToDictionary(g => g.Key, g => g.Sum(p => p.Weight));
        var preferred = weights.Where(g => g.Value > 0).OrderByDescending(g => g.Value).Take(5).Select(g => g.Key).ToArray();
        if (preferred.Length == 0) return [];

        var candidates = await _context.Movies.AsNoTracking().Include(m => m.Genres)
            .Where(m => !favorites.Any(f => f.MovieId == m.Id) && !reviews.Any(r => r.MovieId == m.Id)
                && m.Genres.Any(g => preferred.Contains(g.Id)))
            .OrderByDescending(m => m.Genres.Count(g => preferred.Contains(g.Id)))
            .ThenByDescending(m => m.AverageRating).ThenByDescending(m => m.CreatedAt).ThenBy(m => m.Id)
            .Take(150).ToListAsync(ct);
        return candidates.Select(m => (Movie: m, Score: m.Genres.Sum(g => weights.GetValueOrDefault(g.Id))))
            .Where(hit => hit.Score > 0).OrderByDescending(hit => hit.Score)
            .Take(12).Select(hit => hit.Movie).ToArray();
    }

    public void Remove(Movie movie) => _context.Movies.Remove(movie);
}
