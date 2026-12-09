using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Interfaces;
using CineCatalog_API.Application.Mappings;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;

namespace CineCatalog_API.Application.Services;

public sealed class WatchlistService(IWatchlistRepository entries, IMovieRepository movies,
    IReviewRepository reviews, IClock clock, IUnitOfWork unit) : IWatchlistService
{
    public async Task<IReadOnlyList<MovieResponse>> ListAsync(Guid userId)
    {
        var result = (await entries.ListAsync(userId)).Select(EntityMapper.ToResponse).ToList();
        if (result.Count == 0) return result;
        var ratings = (await reviews.GetByUserIdAsync(userId)).ToDictionary(r => r.MovieId, r => r.Rating.Value);
        foreach (var movie in result)
            if (ratings.TryGetValue(movie.Id, out var rating)) movie.CurrentUserReviewRating = rating;
        return result;
    }

    public async Task SaveAsync(Guid userId, Guid movieId)
    {
        if (await entries.FindAsync(userId, movieId) is not null) return;
        if (await movies.GetByIdAsync(movieId) is null) throw new NotFoundException("Filme não encontrado.");
        entries.Add(WatchlistEntry.Create(userId, movieId, clock.UtcNow));
        await unit.SaveChangesAsync();
    }

    public async Task RemoveAsync(Guid userId, Guid movieId)
    {
        var entry = await entries.FindAsync(userId, movieId);
        if (entry is null) return;
        entries.Remove(entry);
        await unit.SaveChangesAsync();
    }
}
