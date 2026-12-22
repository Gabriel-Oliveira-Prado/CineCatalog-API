using CineCatalog_API.Application.DTOs.Pagination;
namespace CineCatalog_API.Application.Ports;

public record RecentSearch(string Term, DateTime At);
public interface IViewingHistory
{
    Task<List<RecentSearch>> Searches(Guid user, CancellationToken ct);
    Task Remember(Guid user, string term, CancellationToken ct);
    Task Clear(Guid user, CancellationToken ct);
    Task<bool> Seen(Guid user, Guid film, CancellationToken ct);
    Task Mark(Guid user, Guid film, bool watched, CancellationToken ct);
    Task<PagedResult<ActivityItem>> Watched(Guid user, int page, CancellationToken ct);
}
