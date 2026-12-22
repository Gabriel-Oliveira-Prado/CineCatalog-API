using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CineCatalog_API.Infrastructure.Repositories;

public sealed class Discussions(CineCatalogDbContext db, IClock clock) : IDiscussions
{
    private const int Size = 10;
    // Se o comentário for moderado ou o autor suspenso, a conversa deixa de ser exibida.
    private IQueryable<ReviewReply> Visible => db.Set<ReviewReply>().AsNoTracking()
        .Where(r => r.Author.IsActive && r.Review.Comment != "" && r.Review.User.IsActive);

    public async Task<ThreadPage<ReplyCard>> RepliesAsync(Guid review, string? cursor, CancellationToken ct)
    {
        var query = Visible.Where(r => r.ReviewId == review);
        if (TimelineCursor.Read(review,cursor) is { } key)
            query = query.Where(r => r.CreatedAt < key.Date || (r.CreatedAt == key.Date && r.Id.CompareTo(key.Id) < 0));
        var items = await query.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Take(Size + 1).Select(r => new ReplyCard(r.Id, new FollowedPerson(r.AuthorId,r.Author.Name,r.Author.AvatarUrl),
                r.Comment, r.HasSpoiler || r.Review.HasSpoiler, r.CreatedAt,
                r.Mention != null && r.Mention.IsActive ? new FollowedPerson(r.Mention.Id,r.Mention.Name,r.Mention.AvatarUrl) : null))
            .ToListAsync(ct);
        return new(items.Take(Size).ToList(), items.Count > Size
            ? TimelineCursor.Encode(review, items[Size-1].CreatedAt, items[Size-1].Id) : null);
    }

    public async Task<Guid> ReplyAsync(Guid review, Guid actor, string comment, bool spoiler, Guid? mention, CancellationToken ct)
    {
        var reply = ReviewReply.Create(review, actor, comment, mention, spoiler, clock.UtcNow);
        if (!await db.Reviews.AnyAsync(r => r.Id == review && r.Comment != "" && r.User.IsActive, ct))
            throw new NotFoundException("Comentário não encontrado.");
        if (mention is Guid user && !await db.Users.AnyAsync(u => u.Id == user && u.IsActive, ct))
            throw new NotFoundException("Perfil não encontrado.");
        db.Add(reply);
        await db.SaveChangesAsync(ct);
        return reply.Id;
    }

    public async Task DeleteAsync(Guid reply, Guid actor, CancellationToken ct)
    {
        var row = await db.Set<ReviewReply>().SingleOrDefaultAsync(r => r.Id == reply &&
            (r.AuthorId == actor || r.Review.UserId == actor), ct)
            ?? throw new NotFoundException("Resposta não encontrada.");
        db.Remove(row);
        await db.SaveChangesAsync(ct);
    }

    public async Task<ThreadPage<Interaction>> InboxAsync(Guid actor, string? cursor, CancellationToken ct)
    {
        var mentions = db.Reviews.AsNoTracking()
            .Where(r => r.MentionId == actor && r.User.IsActive && r.Comment != "")
            .Select(r => new { r.Id, r.MovieId, r.Movie.Title, ReviewId = r.Id,
                Kind = "mention", r.User.Name, r.CreatedAt });
        var responses = Visible.Where(r => r.AuthorId != actor && (r.Review.UserId == actor || r.MentionId == actor))
            .Select(r => new { r.Id, r.Review.MovieId, r.Review.Movie.Title, r.ReviewId,
                Kind = r.MentionId == actor ? "mention" : "reply", r.Author.Name, r.CreatedAt });
        var rows = mentions.Concat(responses);
        if (TimelineCursor.Read(actor,cursor) is { } key)
            rows = rows.Where(r => r.CreatedAt < key.Date || (r.CreatedAt == key.Date && r.Id.CompareTo(key.Id) < 0));
        var items = await rows.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Take(Size+1).Select(r => new Interaction(r.Id,r.MovieId,r.Title,r.ReviewId,r.Kind,r.Name,r.CreatedAt))
            .ToListAsync(ct);
        return new(items.Take(Size).ToList(), items.Count > Size
            ? TimelineCursor.Encode(actor,items[Size-1].CreatedAt,items[Size-1].Id) : null);
    }
}
