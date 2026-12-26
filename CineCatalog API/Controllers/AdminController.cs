using CineCatalog_API.Application.DTOs.Administration;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Application.Administration;
using CineCatalog_API.Monitoring;
using CineCatalog_API.Application.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineCatalog_API.Controllers;

[ApiController, Authorize, RequiresScreen("admin", true), Route("api/admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminController(IModeration service, AdminSession session, ICatalogCache cache, RequestStats stats, AdminSummary summary) : ControllerBase
{
    private void RequireAccess(string section)
    {
        if (!session.Allows(section)) throw new ForbiddenException("Área restrita.");
    }

    /// <summary>Pesquisa contas pelo início do nome, com filtro opcional por estado ou função.</summary>
    [HttpGet("users")]
    public Task<AdminPage<AdminAccount>> Accounts(string? q, string? filter, CancellationToken ct, int page = 1)
    {
        RequireAccess("users");
        return service.AccountsAsync(q, filter, page, ct);
    }

    /// <summary>Localiza as sinopses pelo início do título do filme.</summary>
    [HttpGet("movies")]
    public Task<AdminPage<AdminMovie>> Movies(string? q, CancellationToken ct, int page = 1)
    {
        RequireAccess("movies");
        return service.MoviesAsync(q, page, ct);
    }

    /// <summary>Busca contas pelo nome sem carregar seus comentários.</summary>
    [HttpGet("comments/authors")]
    public Task<AdminPage<CommentAuthor>> Authors(string? q, CancellationToken ct, int page = 1)
    {
        RequireAccess("comments");
        return service.AuthorsAsync(q, page, ct);
    }

    /// <summary>Consulta os comentários do autor selecionado. Sem userId, a página é vazia.</summary>
    [HttpGet("comments")]
    public Task<AdminPage<AdminComment>> Comments(Guid? userId, CancellationToken ct, int page = 1)
    {
        RequireAccess("comments");
        return service.CommentsAsync(userId, page, ct);
    }

    /// <summary>Consulta denúncias pendentes (pending) ou encerradas (closed), sem identificar o denunciante.</summary>
    [HttpGet("reports")]
    public Task<AdminPage<AdminReport>> Reports(string? q, string? filter, CancellationToken ct, int page = 1)
    {
        RequireAccess("reports");
        return service.ReportsAsync(q, filter, page, ct);
    }

    /// <summary>Busca por operação, nome do autor ou ID do alvo. O filtro opcional restringe o histórico a uma conta.</summary>
    [HttpGet("audit")]
    public Task<AdminPage<AdminAuditEntry>> Audit(string? q, string? filter, CancellationToken ct, int page = 1)
    {
        RequireAccess("audit");
        Guid? accountId = Guid.TryParse(filter, out var id) ? id : null;
        return service.AuditAsync(q, accountId, page, ct);
    }

    [HttpGet("overview")]
    public async Task<object> Overview(CancellationToken ct, bool compact = false)
    {
        var role = session.Level.ToString();
        if (compact || !session.Allows("overview")) return new { role };
        return new { role, catalog = await summary.ReadAsync(service, ct), requests = stats.Snapshot(), cache = cache.Stats };
    }

    [HttpPut("users/{id:guid}/role"), RequiresScreen("admin")]
    public Task Role(Guid id, ChangeAccountRoleRequest data, CancellationToken ct) =>
        service.ChangeRoleAsync(session.ActorId!.Value, id, data.Role, ct);

    [HttpGet("users/{id:guid}/history"), RequiresScreen("admin")]
    public Task<AdminPage<AdminAuditEntry>> History(Guid id, CancellationToken ct, int page = 1) =>
        service.AuditAsync(null, id, page, ct);

    [HttpDelete("users/{id:guid}/session")]
    public Task EndSession(Guid id, CancellationToken ct) =>
        session.Allows("users") ? service.EndSessionAsync(session.ActorId!.Value, id, ct)
            : throw new ForbiddenException("Área restrita.");

    [HttpPut("users/{id:guid}"), RequiresScreen("admin")]
    public Task SetStatus(Guid id, ChangeAccountStatusRequest request, CancellationToken ct)
    {
        session.SetReason(request.Reason);
        if (!request.Active!.Value && session.Reason is not { Length: >= 3 })
            throw new BadRequestException("Informe o motivo da suspensão.");
        return service.SetActiveAsync(session.ActorId!.Value, id, request.Active.Value, ct);
    }

    [HttpPut("movies/{id:guid}"), RequiresScreen("admin")]
    public Task Correct(Guid id, CorrectSynopsisRequest request, CancellationToken ct) => service.CorrectAsync(id, request.Synopsis, ct);

    [HttpDelete("comments/{id:guid}")]
    public Task Remove(Guid id, CancellationToken ct) => session.Allows("comments")
        ? service.RemoveCommentAsync(id, ct) : throw new ForbiddenException("Área restrita.");

    [HttpPut("reports/{id:guid}/resolve")]
    public Task Resolve(Guid id, CancellationToken ct) => session.Allows("reports")
        ? service.ResolveAsync(id, ct) : throw new ForbiddenException("Área restrita.");
}
