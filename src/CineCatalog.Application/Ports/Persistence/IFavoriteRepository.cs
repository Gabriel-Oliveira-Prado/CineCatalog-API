using CineCatalog_API.Domain.Entities;

namespace CineCatalog_API.Application.Ports;

/// <summary>Acessa os vínculos entre a conta e seus filmes favoritos.</summary>
public interface IFavoriteRepository
{
    Task<Favorite?> GetAsync(Guid userId, Guid movieId);
    Task<IReadOnlyList<Movie>> GetUserFavoritesAsync(Guid userId);
    Task AddAsync(Favorite favorite);
    void Remove(Favorite favorite);
}
