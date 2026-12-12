using CineCatalog_API.Application.DTOs.Common;

namespace CineCatalog_API.Application.Ports;

public record ActivityItem(Guid Id, Guid MovieId, string MovieTitle, string Kind, DateTime ActivityAt);
public interface IAccountActivity
{
    Task<PagedResult<ActivityItem>> ListAsync(Guid userId, int page, CancellationToken ct, string? group=null);
    Task<bool> RecordOpenAsync(Guid userId, Guid movieId, CancellationToken ct);
}
