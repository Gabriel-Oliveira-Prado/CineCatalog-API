using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CineCatalog_API.Infrastructure.Repositories;

public sealed class ReviewRepository : IReviewRepository
{
    private readonly CineCatalogDbContext _context;

    public ReviewRepository(CineCatalogDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<Review>> GetByUserIdAsync(Guid userId)
    {
        return await _context.Reviews
            .AsNoTracking()
            .Where(review => review.UserId == userId)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<Review>> GetByMovieIdAsync(Guid movieId)
    {
        return await _context.Reviews
            .AsNoTracking()
            .Include(review => review.User)
            .Where(review => review.MovieId == movieId)
            .OrderByDescending(review => review.CreatedAt)
            .ToListAsync();
    }
}
