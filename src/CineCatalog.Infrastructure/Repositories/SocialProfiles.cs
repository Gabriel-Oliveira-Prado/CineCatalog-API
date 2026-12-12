using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.DTOs.Common;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CineCatalog_API.Infrastructure.Repositories;

public sealed class SocialProfiles(CineCatalogDbContext db) : ISocialProfiles
{
    private const int Size = 12;

    public async Task<SocialProfile?> ReadAsync(Guid id, int favoritesPage, int reviewsPage, CancellationToken ct, int? stars = null)
    {
        var person = await db.Users.AsNoTracking().Where(u => u.IsActive && u.Id == id)
            .Select(u => new { Identity = new ProfileIdentity(u.Id, u.Name, u.AvatarUrl, u.Bio, db.Set<ProfileCover>().Where(p=>p.UserId==u.Id).Select(p=>(Guid?)p.Version).FirstOrDefault()), u.ShareFavorites })
            .SingleOrDefaultAsync(ct);
        if (person is null) return null;
        var favorites = person.ShareFavorites ? await Page(db.Favorites.AsNoTracking()
            .Where(f => f.UserId == id && f.User.IsActive && f.User.ShareFavorites)
            .OrderBy(f => f.Movie.Title).ThenBy(f => f.MovieId)
            .Select(f => new ProfileMovie(f.MovieId, f.Movie.Title, f.Movie.ImageUrl, f.Movie.ReleaseYear, f.Movie.AverageRating)), favoritesPage, ct) : null;
        var rows = db.Reviews.AsNoTracking().Where(r => r.UserId == id && r.User.IsActive);
        if (stars is int value)
        {
            var score = Domain.ValueObjects.ReviewScore.From(value);
            rows = rows.Where(r => r.Rating == score);
        }
        var reviews = await Page(rows
            .OrderByDescending(r => r.UpdatedAt ?? r.CreatedAt).ThenBy(r => r.Id)
            .Select(r => new ProfileReview(r.MovieId, r.Movie.Title, r.Movie.ImageUrl, r.Movie.ReleaseYear, r.Rating.Value, r.Comment, r.UpdatedAt ?? r.CreatedAt)), reviewsPage, ct);
        return new SocialProfile(person.Identity, favorites, reviews);
    }

    private static async Task<PagedResult<T>> Page<T>(IQueryable<T> query, int page, CancellationToken ct)
    {
        var count = await query.CountAsync(ct);
        var items = await query.Skip((page - 1) * Size).Take(Size).ToListAsync(ct);
        return new(items, count, page, Size);
    }
}
