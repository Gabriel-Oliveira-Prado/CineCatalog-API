namespace CineCatalog_API.Application.Ports;

/// <summary>Página de comentários do perfil e indicação de que há mais registros.</summary>
public record CommentPage(IReadOnlyList<RecentComment> Items, bool HasNextPage);
