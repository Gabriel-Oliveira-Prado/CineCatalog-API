using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.DTOs.Common;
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

    public Task<Dictionary<Guid, int>> RatingsAsync(Guid userId, Guid[] movieIds) =>
        _context.Reviews.AsNoTracking()
            .Where(r => r.UserId == userId && movieIds.Contains(r.MovieId))
            .Select(r => new { r.MovieId, r.Rating })
            .ToDictionaryAsync(r => r.MovieId, r => r.Rating.Value);

    public async Task<PagedResult<ReviewActivity>> GetActivityAsync(Guid userId, int page, int size)
    {
        var owned = _context.Reviews.AsNoTracking().Where(review => review.UserId == userId);
        var count = await owned.CountAsync();
        var items = await owned.OrderByDescending(review => review.UpdatedAt ?? review.CreatedAt)
            .ThenBy(review => review.Id)
            .Skip((page - 1) * size).Take(size)
            .Select(review => new ReviewActivity(review.MovieId, review.Movie.Title, review.Rating.Value,
                review.Comment, review.UpdatedAt ?? review.CreatedAt, review.HasSpoiler))
            .ToListAsync();
        return new PagedResult<ReviewActivity>(items, count, page, size);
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
