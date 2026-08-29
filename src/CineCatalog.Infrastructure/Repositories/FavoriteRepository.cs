using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CineCatalog_API.Infrastructure.Repositories;

public sealed class FavoriteRepository : IFavoriteRepository
{
    private readonly CineCatalogDbContext _context;

    public FavoriteRepository(CineCatalogDbContext context)
    {
        _context = context;
    }

    public async Task<Favorite?> GetAsync(Guid userId, Guid movieId)
    {
        return await _context.Favorites
            .FirstOrDefaultAsync(favorite => favorite.UserId == userId && favorite.MovieId == movieId);
    }

    public async Task<IReadOnlyList<Movie>> GetUserFavoritesAsync(Guid userId)
    {
        return await _context.Favorites
            .AsNoTracking()
            .Include(favorite => favorite.Movie)
                .ThenInclude(movie => movie.Genres)
            .Where(favorite => favorite.UserId == userId)
            .Select(favorite => favorite.Movie)
            .ToListAsync();
    }

    public async Task AddAsync(Favorite favorite) => await _context.Favorites.AddAsync(favorite);

    public void Remove(Favorite favorite) => _context.Favorites.Remove(favorite);
}
