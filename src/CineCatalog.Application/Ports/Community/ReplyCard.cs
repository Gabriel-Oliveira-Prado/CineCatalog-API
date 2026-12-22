namespace CineCatalog_API.Application.Ports;

/// <summary>Resposta visível na conversa, com autor, spoiler e pessoa marcada.</summary>
public record ReplyCard(Guid Id, FollowedPerson Author, string Comment, bool HasSpoiler,
    DateTime CreatedAt, FollowedPerson? Mention);
