namespace CineCatalog_API.Application.Ports;

public record AdminItem(Guid Id, string Title, string? Text, bool Active, Guid? ReviewId, string? Reason,
    DateTime? Date, string? Image, string? Label, bool Protected, Guid? TargetId);
public record AdminPage(List<AdminItem> Items, bool HasMore);
public record ActivityDay(DateTime Date, int Reviews, int Accounts);
public record AdminOverview(int Accounts, int Suspended, int Movies, int Comments, int Pending,
    DateTime? LastRefresh, IReadOnlyList<ActivityDay> Week);

public interface IModeration
{
    Task ChangeRoleAsync(Guid actor, Guid user, string role, CancellationToken ct);
    Task LogAsync(Guid actor, string operation, CancellationToken ct);
    Task<AdminOverview> OverviewAsync(CancellationToken ct);
    Task<AdminPage> ListAsync(string section, string search, int page, string? filter, CancellationToken ct);
    Task EndSessionAsync(Guid actor, Guid user, CancellationToken ct);
    Task SetActiveAsync(Guid actor, Guid user, bool active, CancellationToken ct);
    Task CorrectAsync(Guid movie, string synopsis, CancellationToken ct);
    Task ReportAsync(Guid actor, Guid review, string reason, CancellationToken ct);
    Task ResolveAsync(Guid report, CancellationToken ct);
    Task RemoveCommentAsync(Guid review, CancellationToken ct);
}
