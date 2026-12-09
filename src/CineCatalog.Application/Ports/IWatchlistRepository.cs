using CineCatalog_API.Domain.Entities;

namespace CineCatalog_API.Application.Ports;

public interface IWatchlistRepository
{
    Task<IReadOnlyList<Movie>> ListAsync(Guid userId);
    Task<WatchlistEntry?> FindAsync(Guid userId, Guid movieId);
    void Add(WatchlistEntry entry);
    void Remove(WatchlistEntry entry);
}
