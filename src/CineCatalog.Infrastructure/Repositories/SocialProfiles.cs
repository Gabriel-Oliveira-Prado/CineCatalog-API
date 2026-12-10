using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.DTOs.Common;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CineCatalog_API.Infrastructure.Repositories;

public sealed class SocialProfiles(CineCatalogDbContext db) : ISocialProfiles
{
    private const int Size = 12;

    public Task<PagedResult<ProfileIdentity>> FindAsync(string name, int page, CancellationToken ct) =>
        Page(db.Users.AsNoTracking().Where(u => u.IsActive && u.Name.Contains(name))
            .OrderBy(u => u.Name).ThenBy(u => u.Id)
            .Select(u => new ProfileIdentity(u.Id, u.Name, u.AvatarUrl)), page, ct);

    public async Task<SocialProfile?> ReadAsync(Guid id, int favoritesPage, int reviewsPage, CancellationToken ct)
    {
        var person = await db.Users.AsNoTracking().Where(u => u.IsActive && u.Id == id)
            .Select(u => new { Identity = new ProfileIdentity(u.Id, u.Name, u.AvatarUrl), u.ShareFavorites })
            .SingleOrDefaultAsync(ct);
        if (person is null) return null;
        var favorites = person.ShareFavorites ? await Page(db.Favorites.AsNoTracking()
            .Where(f => f.UserId == id && f.User.IsActive && f.User.ShareFavorites)
            .OrderBy(f => f.Movie.Title).ThenBy(f => f.MovieId)
            .Select(f => new ProfileMovie(f.MovieId, f.Movie.Title, f.Movie.ImageUrl, f.Movie.ReleaseYear)), favoritesPage, ct) : null;
        var reviews = await Page(db.Reviews.AsNoTracking().Where(r => r.UserId == id && r.User.IsActive)
            .OrderByDescending(r => r.UpdatedAt ?? r.CreatedAt).ThenBy(r => r.Id)
            .Select(r => new ReviewActivity(r.MovieId, r.Movie.Title, r.Rating.Value, r.Comment, r.UpdatedAt ?? r.CreatedAt)), reviewsPage, ct);
        return new SocialProfile(person.Identity, favorites, reviews);
    }

    private static async Task<PagedResult<T>> Page<T>(IQueryable<T> query, int page, CancellationToken ct)
    {
        var count = await query.CountAsync(ct);
        var items = await query.Skip((page - 1) * Size).Take(Size).ToListAsync(ct);
        return new(items, count, page, Size);
    }
}
