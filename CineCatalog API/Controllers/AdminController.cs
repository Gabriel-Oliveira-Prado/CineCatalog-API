using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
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
    public record Status([Required] bool? Active, [MaxLength(180)] string? Reason);
    public record Correction([Required, MaxLength(4000)] string Synopsis);

    [HttpGet("comments/authors")]
    public Task<AdminPage> Authors(string? q, CancellationToken ct, int page = 1)
        => session.Allows("comments") ? service.ListAsync("comment-authors", q?.Trim() ?? "", page, null, ct)
            : throw new ForbiddenException("Área restrita.");

    [HttpGet("{section}")]
    public Task<AdminPage> List(string section, string? q, string? filter, CancellationToken ct, int page = 1, Guid? userId = null)
        => session.Allows(section) ? service.ListAsync(section, q?.Trim() ?? "", page,
            section == "comments" ? userId?.ToString() : filter, ct)
            : throw new ForbiddenException("Área restrita.");

    [HttpGet("overview")]
    public async Task<object> Overview(CancellationToken ct, bool compact = false)
    {
        var role = session.Level.ToString();
        if (compact || !session.Allows("overview")) return new { role };
        return new { role, catalog = await summary.ReadAsync(service, ct), requests = stats.Snapshot(), cache = cache.Stats };
    }

    public record TeamRole([Required] string Role);
    [HttpPut("users/{id:guid}/role"), RequiresScreen("admin")]
    public Task Role(Guid id, TeamRole data, CancellationToken ct) =>
        service.ChangeRoleAsync(session.ActorId!.Value, id, data.Role, ct);

    [HttpGet("users/{id:guid}/history"), RequiresScreen("admin")]
    public Task<AdminPage> History(Guid id, CancellationToken ct, int page = 1) =>
        service.ListAsync("audit", "", page, id.ToString(), ct);

    [HttpDelete("users/{id:guid}/session")]
    public Task EndSession(Guid id, CancellationToken ct) =>
        session.Allows("users") ? service.EndSessionAsync(session.ActorId!.Value, id, ct)
            : throw new ForbiddenException("Área restrita.");

    [HttpPut("users/{id:guid}"), RequiresScreen("admin")]
    public Task SetStatus(Guid id, Status request, CancellationToken ct)
    {
        session.SetReason(request.Reason);
        if (!request.Active!.Value && session.Reason is not { Length: >= 3 })
            throw new BadRequestException("Informe o motivo da suspensão.");
        return service.SetActiveAsync(session.ActorId!.Value, id, request.Active.Value, ct);
    }

    [HttpPut("movies/{id:guid}"), RequiresScreen("admin")]
    public Task Correct(Guid id, Correction request, CancellationToken ct) => service.CorrectAsync(id, request.Synopsis, ct);

    [HttpDelete("comments/{id:guid}")]
    public Task Remove(Guid id, CancellationToken ct) => session.Allows("comments")
        ? service.RemoveCommentAsync(id, ct) : throw new ForbiddenException("Área restrita.");

    [HttpPut("reports/{id:guid}/resolve")]
    public Task Resolve(Guid id, CancellationToken ct) => session.Allows("reports")
        ? service.ResolveAsync(id, ct) : throw new ForbiddenException("Área restrita.");
}

[ApiController, Authorize, Route("api/reports")]
public sealed class ReportsController(IModeration service) : ControllerBase
{
    public record Report([Required, MaxLength(32)] string Reason);

    [HttpPost("{review:guid}")]
    public Task Submit(Guid review, Report request, CancellationToken ct) =>
        service.ReportAsync(Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), review, request.Reason, ct);
}
