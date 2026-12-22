namespace CineCatalog_API.Application.Ports;

public record Relation(bool Following, bool FollowsYou);
public record Connection(Guid Id, string Name, string? AvatarUrl, bool Following, bool FollowsYou);
public record PeoplePage(List<Connection> Items, Guid? NextCursor);
public record ReplyCard(Guid Id, FollowedPerson Author, string Comment, bool HasSpoiler,
    DateTime CreatedAt, FollowedPerson? Mention);
public record Interaction(Guid Id, Guid MovieId, string MovieTitle, Guid ReviewId,
    string Kind, string Author, DateTime CreatedAt);
public record ThreadPage<T>(IReadOnlyList<T> Items, string? NextCursor);

public interface IDiscussions
{
    Task<ThreadPage<ReplyCard>> RepliesAsync(Guid review, string? cursor, CancellationToken ct);
    Task<Guid> ReplyAsync(Guid review, Guid actor, string comment, bool spoiler, Guid? mention, CancellationToken ct);
    Task DeleteAsync(Guid reply, Guid actor, CancellationToken ct);
    Task<ThreadPage<Interaction>> InboxAsync(Guid actor, string? cursor, CancellationToken ct);
}
