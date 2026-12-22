using CineCatalog_API.Application.DTOs.Pagination;

namespace CineCatalog_API.Application.Ports;

public record ActivityItem(Guid Id, Guid MovieId, string MovieTitle, string Kind, DateTime ActivityAt);
public record HistoryPage(IReadOnlyList<HistoryItem> Items, string? NextCursor);
public sealed record HistoryItem
{
    public Guid Id { get; init; }
    public Guid MovieId { get; init; }
    public required string MovieTitle { get; init; }
    public required string Kind { get; init; }
    public DateTime ActivityAt { get; init; }
    public int? Rating { get; init; }
    public string? Comment { get; init; }
    public bool HasSpoiler { get; init; }
}

public interface IAccountActivity
{
    Task<HistoryPage> HistoryAsync(Guid userId, string group, string? cursor, CancellationToken ct);
    Task<PagedResult<ActivityItem>> ListAsync(Guid userId, int page, CancellationToken ct, string? group=null);
    Task<bool> RecordOpenAsync(Guid userId, Guid movieId, CancellationToken ct);
}
