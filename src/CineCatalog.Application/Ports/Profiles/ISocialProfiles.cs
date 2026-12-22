using CineCatalog_API.Application.DTOs.Pagination;

namespace CineCatalog_API.Application.Ports;

/// <summary>Consulta o perfil público ou próprio. A identidade da sessão define o acesso às informações privadas.</summary>
public interface ISocialProfiles
{
    Task<PagedResult<ProfileMovie>> PublicListAsync(Guid id, Guid listId, int page, CancellationToken ct);
    Task<CommentPage> CommentsAsync(Guid id, int page, CancellationToken ct, bool oldest = false);
    Task RecommendAsync(Guid owner, Guid[] movies, CancellationToken ct);
    Task<SocialProfile?> ReadAsync(Guid id, int favoritesPage, int reviewsPage, CancellationToken ct, int? stars = null, bool own = false);
}
