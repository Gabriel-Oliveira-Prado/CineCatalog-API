using CineCatalog_API.Application.DTOs;

namespace CineCatalog_API.Application.Interfaces;

public interface IWatchlistService
{
    Task<IReadOnlyList<MovieResponse>> ListAsync(Guid userId);
    Task SaveAsync(Guid userId, Guid movieId);
    Task RemoveAsync(Guid userId, Guid movieId);
}
