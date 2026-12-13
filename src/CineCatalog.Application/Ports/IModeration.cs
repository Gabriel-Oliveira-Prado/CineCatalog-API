namespace CineCatalog_API.Application.Ports;

public record AdminItem(Guid Id, string Title, string? Text, bool Active, Guid? ReviewId, string? Reason);
public record AdminPage(List<AdminItem> Items, bool HasMore);

public interface IModeration
{
    Task<AdminPage> ListAsync(string section, string search, int page, CancellationToken ct);
    Task SetActiveAsync(Guid actor, Guid user, bool active, CancellationToken ct);
    Task CorrectAsync(Guid movie, string synopsis, CancellationToken ct);
    Task ReportAsync(Guid actor, Guid review, string reason, CancellationToken ct);
    Task ResolveAsync(Guid report, CancellationToken ct);
    Task RemoveCommentAsync(Guid review, CancellationToken ct);
}
