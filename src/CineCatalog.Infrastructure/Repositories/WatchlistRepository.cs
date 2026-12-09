using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CineCatalog_API.Infrastructure.Repositories;

public sealed class WatchlistRepository(CineCatalogDbContext db) : IWatchlistRepository
{
    public async Task<IReadOnlyList<Movie>> ListAsync(Guid userId)
    {
        var entries = await db.Set<WatchlistEntry>().AsNoTracking().Where(e => e.UserId == userId)
            .Include(e => e.Movie).ThenInclude(m => m.Genres)
            .OrderByDescending(e => e.AddedAt).ThenBy(e => e.MovieId)
            .ToListAsync();
        return entries.Select(e => e.Movie).ToList();
    }

    public async Task<WatchlistEntry?> FindAsync(Guid userId, Guid movieId) =>
        await db.Set<WatchlistEntry>().FindAsync(userId, movieId);

    public void Add(WatchlistEntry entry) => db.Set<WatchlistEntry>().Add(entry);
    public void Remove(WatchlistEntry entry) => db.Set<WatchlistEntry>().Remove(entry);
}
