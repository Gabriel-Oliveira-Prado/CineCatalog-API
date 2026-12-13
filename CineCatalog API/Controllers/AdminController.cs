using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CineCatalog_API.Application.Ports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineCatalog_API.Controllers;

[ApiController, Authorize, RequiresScreen("admin"), Route("api/admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminController(IModeration service) : ControllerBase
{
    public record Status([Required] bool? Active);
    public record Correction([Required, MaxLength(4000)] string Synopsis);

    [HttpGet("{section}")]
    public Task<AdminPage> List(string section, string? q, CancellationToken ct, int page = 1)
        => service.ListAsync(section, q?.Trim() ?? "", page, ct);

    [HttpPut("users/{id:guid}")]
    public Task SetStatus(Guid id, Status request, CancellationToken ct) =>
        service.SetActiveAsync(Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), id, request.Active!.Value, ct);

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
