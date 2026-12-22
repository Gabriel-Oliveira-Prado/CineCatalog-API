using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Mappings;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CineCatalog_API.Infrastructure.Repositories;

// Consultas de leitura não materializam o agregado de escrita com todas as avaliações.
public sealed class FilmPage(CineCatalogDbContext db) : IFilmPage
{
    public async Task<MovieDetailResponse> DetailsAsync(Guid id, CancellationToken ct)
    {
        var movie = await db.Movies.AsNoTracking().Include(x => x.Genres).SingleOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Filme não encontrado.");
        return EntityMapper.ToDetailResponse(movie);
    }

    public async Task<ReviewPage> ReviewsAsync(Guid id, Guid? viewer, string? cursor, CancellationToken ct)
    {
        const int size = 4;
        var after = TimelineCursor.Read(id, cursor);
        if (after is null && !await db.Movies.AnyAsync(m => m.Id == id, ct))
            throw new NotFoundException("Filme não encontrado.");

        var reviews = db.Reviews.AsNoTracking().Where(r => r.MovieId == id && r.User.IsActive);
        ReviewResponse? mine = null;
        if (viewer is Guid user)
        {
            if (after is null) mine = await Cards(reviews.Where(r => r.UserId == user)).SingleOrDefaultAsync(ct);
            reviews = reviews.Where(r => r.UserId != user);
        }
        if (after is { } key)
            reviews = reviews.Where(r => r.CreatedAt < key.Date || (r.CreatedAt == key.Date && r.Id.CompareTo(key.Id) < 0));

        var rows = await Cards(reviews.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Take(size + 1)).ToListAsync(ct);
        var next = rows.Count > size ? TimelineCursor.Encode(id, rows[size-1].CreatedAt, rows[size-1].Id) : null;
        return new(rows.Take(size).ToList(), next, mine);
    }

    public async Task<ReviewResponse> ConversationAsync(Guid id, Guid review, CancellationToken ct) =>
        await Cards(db.Reviews.AsNoTracking().Where(r => r.Id == review && r.MovieId == id &&
            r.Comment != "" && r.User.IsActive)).SingleOrDefaultAsync(ct)
            ?? throw new NotFoundException("Conversa indisponível.");

    private IQueryable<ReviewResponse> Cards(IQueryable<Review> reviews) =>
        reviews.Select(r => new ReviewResponse {
            Id = r.Id, MovieId = r.MovieId, UserId = r.UserId, UserName = r.User.Name, UserAvatarUrl = r.User.AvatarUrl,
            Rating = r.Rating.Value, Comment = r.Comment, HasSpoiler = r.HasSpoiler,
            CreatedAt = r.CreatedAt, UpdatedAt = r.UpdatedAt,
            Mention = r.Mention != null && r.Mention.IsActive
                ? new FollowedPerson(r.Mention.Id, r.Mention.Name, r.Mention.AvatarUrl) : null,
            ReplyCount = r.Comment == "" ? 0 : db.Set<ReviewReply>().Count(x => x.ReviewId == r.Id && x.Author.IsActive)
        });
}
