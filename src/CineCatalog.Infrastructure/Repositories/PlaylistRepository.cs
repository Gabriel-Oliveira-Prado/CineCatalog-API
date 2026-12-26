using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CineCatalog_API.Infrastructure.Repositories;

public sealed class PlaylistRepository(CineCatalogDbContext db) : IPlaylistRepository
{
    private DbSet<MovieList> Lists => db.Set<MovieList>();

    public Task<MovieList?> FindOwnedAsync(Guid owner, Guid id, CancellationToken ct) =>
        Lists.SingleOrDefaultAsync(list => list.UserId == owner && list.Id == id, ct);

    public Task<MovieList?> FindPublishedAsync(Guid id, CancellationToken ct) =>
        Lists.AsNoTracking().Include(list => list.Items)
            .SingleOrDefaultAsync(list => list.Id == id && list.IsPublic &&
                db.Users.Any(user => user.Id == list.UserId && user.IsActive), ct);

    public Task<bool> HasNameAsync(Guid owner, Guid exceptId, string name, CancellationToken ct) =>
        Lists.AnyAsync(list => list.UserId == owner && list.Id != exceptId &&
            list.Name.ToLower() == name.ToLower(), ct);

    public void Add(MovieList playlist) => Lists.Add(playlist);
}
