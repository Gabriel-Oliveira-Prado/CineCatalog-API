using CineCatalog_API.Application.DTOs.Pagination;

namespace CineCatalog_API.Application.Ports;

/// <summary>Registra visitas e consulta a atividade da própria conta.</summary>
public interface IAccountActivity
{
    Task<HistoryPage> HistoryAsync(Guid userId, string group, string? cursor, CancellationToken ct);
    Task<PagedResult<ActivityItem>> ListAsync(Guid userId, int page, CancellationToken ct, string? group=null);
    Task<bool> RecordOpenAsync(Guid userId, Guid movieId, CancellationToken ct);
}
