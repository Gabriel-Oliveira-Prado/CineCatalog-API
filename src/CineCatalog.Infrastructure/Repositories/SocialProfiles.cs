using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.DTOs.Pagination;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Domain.Exceptions;
using CineCatalog_API.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CineCatalog_API.Infrastructure.Repositories;

public sealed class SocialProfiles(CineCatalogDbContext db) : ISocialProfiles
{
    private const int Size = 12;
    private const int PreviewSize = 8;

    // Uma linha extra indica se há outra página, sem contar todos os comentários.
    public async Task<CommentPage> CommentsAsync(Guid id, int page, CancellationToken ct, bool oldest = false)
    {
        const int size = 4;
        var rows = db.Reviews.AsNoTracking()
            .Where(r => r.UserId == id && r.User.IsActive && r.Comment != null && r.Comment.Trim() != "");
        var ordered = oldest ? rows.OrderBy(r => r.UpdatedAt ?? r.CreatedAt)
            : rows.OrderByDescending(r => r.UpdatedAt ?? r.CreatedAt);
        var comments = await ordered.ThenBy(r => r.Id)
            .Skip((page - 1) * size).Take(size + 1)
            .Select(r => new RecentComment(r.MovieId, r.Movie.Title, r.Movie.ImageUrl, r.Comment, r.Rating.Value,
                r.UpdatedAt ?? r.CreatedAt, r.UpdatedAt != null, r.HasSpoiler, r.Id)).ToListAsync(ct);
        return new CommentPage(comments.Take(size).ToList(), comments.Count > size);
    }

    // Revalida a publicação em cada página, até quando o visitante conhece o ID da lista.
    private IQueryable<MovieList> Published(Guid id) => db.Set<MovieList>().AsNoTracking()
        .Where(l => l.UserId == id && l.IsPublic && db.Users.Any(u => u.Id == l.UserId && u.IsActive));

    public Task<PagedResult<ProfileMovie>> PublicListAsync(Guid id, Guid listId, int page, CancellationToken ct) =>
        Page(Published(id).Where(l => l.Id == listId).SelectMany(l => l.Items)
            .OrderBy(i => i.Position).ThenBy(i => i.MovieId).Select(i => i.Movie)
            .Select(m => new ProfileMovie(m.Id, m.Title, m.ImageUrl, m.ReleaseYear, m.AverageRating)), page, ct);

    private static IQueryable<ProfileReview> ReviewCards(IQueryable<Review> rows) =>
        rows.OrderByDescending(r => r.UpdatedAt ?? r.CreatedAt).ThenBy(r => r.Id)
            .Select(r => new ProfileReview(r.MovieId, r.Movie.Title, r.Movie.ImageUrl, r.Movie.ReleaseYear,
                r.Rating.Value, r.Comment, r.UpdatedAt ?? r.CreatedAt, r.HasSpoiler,
                r.Movie.AverageRating, r.Movie.ReviewsCount));

    // UNION ALL limita a prévia por faixa no banco em uma consulta, sem depender de APPLY.
    private static async Task<IReadOnlyList<ProfileTier>> ReadTiersAsync(IQueryable<Review> rows,
        IReadOnlyDictionary<int, int> counts, CancellationToken ct)
    {
        var previewIds = counts.Keys.Select(value =>
        {
            var score = Domain.ValueObjects.ReviewScore.From(value);
            return rows.Where(r => r.Rating == score)
                .OrderByDescending(r => r.UpdatedAt ?? r.CreatedAt).ThenBy(r => r.Id)
                .Select(r => r.Id).Take(PreviewSize);
        }).Aggregate((left, right) => left.Concat(right));

        var cards = await ReviewCards(rows.Where(r => previewIds.Contains(r.Id))).ToListAsync(ct);
        return cards.GroupBy(r => r.Rating).OrderByDescending(g => g.Key)
            .Select(g => new ProfileTier(g.Key, counts[g.Key], g.ToArray())).ToArray();
    }

    public async Task<SocialProfile?> ReadAsync(Guid id, int favoritesPage, int reviewsPage, CancellationToken ct, int? stars = null, bool own = false)
    {
        var person = await db.Users.AsNoTracking().Where(u => u.IsActive && u.Id == id)
            .Select(u => new { Identity = new ProfileIdentity(u.Id, u.Name, u.AvatarUrl, u.Bio, db.Set<ProfileCover>().Where(p=>p.UserId==u.Id).Select(p=>(Guid?)p.Version).FirstOrDefault()), u.ShareFavorites,
                Following = db.Set<Follow>().Count(f => f.FollowerId == u.Id && f.Author.IsActive) })
            .SingleOrDefaultAsync(ct);
        if (person is null) return null;
        var visible = person.ShareFavorites || own;
        var favorites = visible ? await Page(db.Favorites.AsNoTracking()
            .Where(f => f.UserId == id && f.User.IsActive && (own || f.User.ShareFavorites))
            .OrderBy(f => f.Movie.Title).ThenBy(f => f.MovieId)
            .Select(f => new ProfileMovie(f.MovieId, f.Movie.Title, f.Movie.ImageUrl, f.Movie.ReleaseYear, f.Movie.AverageRating)), favoritesPage, ct) : null;
        var rows = db.Reviews.AsNoTracking().Where(r => r.UserId == id && r.User.IsActive);
        // Totais independentes da página e do filtro de notas.
        // O banco devolve no máximo seis totais e três gêneros, mesmo com milhares de avaliações.
        var groups = await rows.GroupBy(r => r.Rating)
            .Select(g => new { Score = g.Key, Total = g.Count() }).ToListAsync(ct);
        var ratings = groups.ToDictionary(g => g.Score.Value, g => g.Total);
        var rated = ratings.Values.Sum();
        var points = ratings.Sum(pair => (long)pair.Key * pair.Value);
        var b = Domain.ValueObjects.ReviewScore.From(4);
        var a = Domain.ValueObjects.ReviewScore.From(5);
        var s = Domain.ValueObjects.ReviewScore.From(6);
        string[] topGenres = ratings.Keys.Any(score => score >= 4)
            ? await rows.Where(r => r.Rating == b || r.Rating == a || r.Rating == s)
                .SelectMany(r => r.Movie.Genres).GroupBy(g => g.Name)
                .OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
                .Take(3).Select(g => g.Key).ToArrayAsync(ct)
            : [];
        var ids = rows.Select(r => r.MovieId);
        if (visible) ids = ids.Union(db.Favorites.Where(f => f.UserId == id && (own || f.User.ShareFavorites)).Select(f => f.MovieId));
        var times = await db.Movies.Where(m => ids.Contains(m.Id)).GroupBy(m => 1)
            .Select(g => new { Minutes = g.Sum(m => (long)m.DurationMinutes), Known = g.Count(m => m.DurationMinutes > 0), Films = g.Count() })
            .SingleOrDefaultAsync(ct);
        var stats = new ProfileStats(rated, rated == 0 ? 0 : (double)points / rated,
            times?.Minutes ?? 0, times?.Known ?? 0, topGenres, times?.Films ?? 0, visible);
        // A página pública nunca consulta o histórico privado, nem mesmo para a contagem.
        var since = DateTime.UtcNow.AddHours(-3).Date.AddDays(-364).AddHours(3);
        var events = own ? db.Set<ActivityEntry>().Where(e => e.UserId == id).Select(e => e.ActivityAt)
            : rows.Select(e => e.CreatedAt);
        var days = await events.Where(at => at >= since).GroupBy(at => at.AddHours(-3).Date)
            .Select(g => new ProfileDay(g.Key, g.Count())).ToListAsync(ct);
        var comments = await CommentsAsync(id, 1, ct);
        if (stars is int value)
        {
            var score = Domain.ValueObjects.ReviewScore.From(value);
            rows = rows.Where(r => r.Rating == score);
        }
        var reviews = await Page(ReviewCards(rows), reviewsPage, ct);
        IReadOnlyList<ProfileTier> tiers = [];
        if (stars is null && reviewsPage == 1 && reviews.TotalCount > 0 && ratings.Count > 0)
        {
            // Quando cabe em uma página, não há necessidade de fazer outra consulta.
            tiers = reviews.TotalCount <= Size
                ? reviews.Items.GroupBy(r => r.Rating).OrderByDescending(g => g.Key)
                    .Select(g => new ProfileTier(g.Key, g.Count(), g.Take(PreviewSize).ToArray())).ToArray()
                : await ReadTiersAsync(rows, ratings, ct);
        }
        var highlights = await db.Set<FavoriteHighlight>().AsNoTracking()
            .Where(h => h.UserId == id && (own || h.Favorite.User.ShareFavorites))
            .OrderBy(h => h.Position).Select(h => h.Favorite.Movie)
            .Select(m => new ProfileMovie(m.Id, m.Title, m.ImageUrl, m.ReleaseYear, m.AverageRating)).ToListAsync(ct);
        var followers = await db.Set<Follow>().CountAsync(f => f.AuthorId == id && db.Users.Any(u => u.IsActive && u.Id == f.FollowerId), ct);
        var picks = await db.Set<ProfileRecommendation>().Where(p => p.UserId == id)
            .OrderBy(p => p.Position).Select(p => p.Movie)
            .Select(m => new ProfileMovie(m.Id, m.Title, m.ImageUrl, m.ReleaseYear, m.AverageRating)).ToListAsync(ct);
        var lists = await Published(id).OrderBy(l => l.Name)
            .Select(l => new ProfileList(l.Id, l.Name, l.Items.Count)).ToListAsync(ct);
        return new SocialProfile(person.Identity, favorites, reviews, stats, comments.Items, highlights, followers,
            comments.HasNextPage, person.ShareFavorites, picks, days, lists, tiers, person.Following);
    }

    public async Task RecommendAsync(Guid owner, Guid[] movies, CancellationToken ct)
    {
        var picks = ProfileRecommendation.Select(owner, movies);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (movies.Length > 0 && await db.Movies.CountAsync(m => movies.Contains(m.Id), ct) != movies.Length)
            throw new DomainValidationException("Um dos filmes não está disponível.");
        await db.Set<ProfileRecommendation>().Where(r => r.UserId == owner).ExecuteDeleteAsync(ct);
        db.AddRange(picks);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    private static async Task<PagedResult<T>> Page<T>(IQueryable<T> query, int page, CancellationToken ct)
    {
        var count = await query.CountAsync(ct);
        var items = await query.Skip((page - 1) * Size).Take(Size).ToListAsync(ct);
        return new(items, count, page, Size);
    }
}
