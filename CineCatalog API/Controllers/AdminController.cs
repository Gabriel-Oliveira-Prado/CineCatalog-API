using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Application.Administration;
using CineCatalog_API.Monitoring;
using CineCatalog_API.Application.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineCatalog_API.Controllers;

[ApiController, Authorize, RequiresScreen("admin"), Route("api/admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminController(IModeration service, AdminSession session, ICatalogCache cache, RequestStats stats) : ControllerBase
{
    public record Status([Required] bool? Active, [MaxLength(180)] string? Reason);
    public record Correction([Required, MaxLength(4000)] string Synopsis);

    [HttpGet("{section}")]
    public Task<AdminPage> List(string section, string? q, string? filter, CancellationToken ct, int page = 1)
        => service.ListAsync(section, q?.Trim() ?? "", page, filter, ct);

    [HttpGet("overview")]
    public async Task<object> Overview(CancellationToken ct) =>
        new { catalog = await service.OverviewAsync(ct), requests = stats.Snapshot(), cache = cache.Stats };

    [HttpDelete("users/{id:guid}/session")]
    public Task EndSession(Guid id, CancellationToken ct) =>
        service.EndSessionAsync(session.ActorId!.Value, id, ct);

    [HttpPut("users/{id:guid}")]
    public Task SetStatus(Guid id, Status request, CancellationToken ct)
    {
        session.SetReason(request.Reason);
        if (!request.Active!.Value && session.Reason is not { Length: >= 3 })
            throw new BadRequestException("Informe o motivo da suspensão.");
        return service.SetActiveAsync(session.ActorId!.Value, id, request.Active.Value, ct);
    }

    [HttpPut("movies/{id:guid}")]
    public Task Correct(Guid id, Correction request, CancellationToken ct) => service.CorrectAsync(id, request.Synopsis, ct);

    [HttpDelete("comments/{id:guid}")]
    public Task Remove(Guid id, CancellationToken ct) => service.RemoveCommentAsync(id, ct);

    [HttpPut("reports/{id:guid}/resolve")]
    public Task Resolve(Guid id, CancellationToken ct) => service.ResolveAsync(id, ct);
}

[ApiController, Authorize, Route("api/reports")]
public sealed class ReportsController(IModeration service) : ControllerBase
{
    public record Report([Required, MaxLength(32)] string Reason);

    [HttpPost("{review:guid}")]
    public Task Submit(Guid review, Report request, CancellationToken ct) =>
        service.ReportAsync(Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), review, request.Reason, ct);
}
