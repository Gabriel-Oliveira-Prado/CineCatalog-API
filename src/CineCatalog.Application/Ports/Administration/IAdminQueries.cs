using CineCatalog_API.Application.DTOs.Administration;

namespace CineCatalog_API.Application.Ports;

/// <summary>Consultas do painel: cada método recebe apenas os filtros aceitos pela seção.</summary>
public interface IAdminQueries
{
    Task<AdminOverview> OverviewAsync(CancellationToken ct);
    Task<AdminPage<AdminAccount>> AccountsAsync(string? search, string? filter, int page, CancellationToken ct);
    Task<AdminPage<AdminMovie>> MoviesAsync(string? search, int page, CancellationToken ct);
    Task<AdminPage<CommentAuthor>> AuthorsAsync(string? search, int page, CancellationToken ct);
    Task<AdminPage<AdminComment>> CommentsAsync(Guid? userId, int page, CancellationToken ct);
    Task<AdminPage<AdminReport>> ReportsAsync(string? search, string? filter, int page, CancellationToken ct);
    Task<AdminPage<AdminAuditEntry>> AuditAsync(string? search, Guid? accountId, int page, CancellationToken ct);
}
