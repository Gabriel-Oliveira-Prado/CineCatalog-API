namespace CineCatalog_API.Application.Ports;

/// <summary>Comentário do perfil. ReviewId aponta para a conversa específica na ficha.</summary>
public record RecentComment(Guid MovieId, string Title, string ImageUrl, string Comment, int Rating, DateTime Date, bool Edited, bool HasSpoiler, Guid ReviewId);
