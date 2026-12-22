namespace CineCatalog_API.Application.Ports;

/// <summary>Consulta conversas e executa ações em nome do usuário da sessão.</summary>
public interface IDiscussions
{
    Task<ThreadPage<ReplyCard>> RepliesAsync(Guid review, string? cursor, CancellationToken ct);
    Task<Guid> ReplyAsync(Guid review, Guid actor, string comment, bool spoiler, Guid? mention, CancellationToken ct);
    Task DeleteAsync(Guid reply, Guid actor, CancellationToken ct);
    Task<ThreadPage<Interaction>> InboxAsync(Guid actor, string? cursor, CancellationToken ct);
}
