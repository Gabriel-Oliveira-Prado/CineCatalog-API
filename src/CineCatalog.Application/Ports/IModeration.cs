namespace CineCatalog_API.Application.Ports;

/// <summary>Porta da moderação. Nos comandos autenticados, actor é o ID da sessão e nunca vem do corpo HTTP.</summary>
public interface IModeration : IAdminQueries
{
    Task ChangeRoleAsync(Guid actor, Guid user, string role, CancellationToken ct);
    Task LogAsync(Guid actor, string operation, CancellationToken ct);
    Task EndSessionAsync(Guid actor, Guid user, CancellationToken ct);
    Task SetActiveAsync(Guid actor, Guid user, bool active, CancellationToken ct);
    Task CorrectAsync(Guid movie, string synopsis, CancellationToken ct);
    Task ReportAsync(Guid actor, Guid review, string reason, CancellationToken ct);
    Task ResolveAsync(Guid report, CancellationToken ct);
    Task RemoveCommentAsync(Guid review, CancellationToken ct);
}
