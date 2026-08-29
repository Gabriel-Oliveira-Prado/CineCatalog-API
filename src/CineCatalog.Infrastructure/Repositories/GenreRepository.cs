using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CineCatalog_API.Infrastructure.Repositories;

public sealed class GenreRepository : IGenreRepository
{
    private readonly CineCatalogDbContext _context;

    public GenreRepository(CineCatalogDbContext context)
    {
        _context = context;
    }

    public async Task<Genre?> GetByIdAsync(Guid id)
    {
        return await _context.Genres
            .Include(genre => genre.Movies)
            .FirstOrDefaultAsync(genre => genre.Id == id);
    }

    public async Task<Genre?> GetByNameAsync(string name)
    {
        var normalizedName = name.Trim().ToLower();
        return await _context.Genres.FirstOrDefaultAsync(genre => genre.Name.ToLower() == normalizedName);
    }

    public async Task<IReadOnlyList<Genre>> GetAllAsync() => await _context.Genres.AsNoTracking().ToListAsync();

    public async Task<bool> IsOnlyGenreForAnyMovieAsync(Guid genreId)
    {
        return await _context.Movies
            .AsNoTracking()
            .AnyAsync(movie =>
                movie.Genres.Any(genre => genre.Id == genreId)
                && !movie.Genres.Any(genre => genre.Id != genreId));
    }

    public async Task AddAsync(Genre genre) => await _context.Genres.AddAsync(genre);

    public void Remove(Genre genre) => _context.Genres.Remove(genre);
}
