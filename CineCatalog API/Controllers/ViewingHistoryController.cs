using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Contracts.Activity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineCatalog_API.Controllers;

[ApiController, Authorize, RequiresScreen("activity"), Route("api/me")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ViewingHistoryController(IViewingHistory history) : ControllerBase
{
    // As buscas e os filmes assistidos pertencem ao usuário autenticado, nunca a um ID da URL.
    private Guid Viewer => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("searches")]
    public Task<List<RecentSearch>> Searches(CancellationToken ct) => history.Searches(Viewer, ct);

    [HttpPost("searches")]
    public Task Record(RecordSearchRequest data, CancellationToken ct) => history.Remember(Viewer, data.Term, ct);

    /// <summary>Limpa apenas as pesquisas, sem remover os filmes assistidos.</summary>
    [HttpDelete("searches")]
    public Task Clear(CancellationToken ct) => history.Clear(Viewer, ct);

    [HttpGet("watched")]
    public async Task<IActionResult> List([FromQuery, Range(1, 1_000_000)] int page = 1, CancellationToken ct = default)
        => Ok(await history.Watched(Viewer, page, ct));

    [HttpGet("watched/{film:guid}")]
    public Task<bool> Seen(Guid film, CancellationToken ct) => history.Seen(Viewer, film, ct);

    [HttpPut("watched/{film:guid}")]
    public Task Watch(Guid film, CancellationToken ct) => history.Mark(Viewer, film, true, ct);

    [HttpDelete("watched/{film:guid}")]
    public Task Undo(Guid film, CancellationToken ct) => history.Mark(Viewer, film, false, ct);
}
