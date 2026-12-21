using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CineCatalog_API.Application.Ports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineCatalog_API.Controllers;

[Authorize, ApiController, Route("api/me/activity"), ResponseCache(NoStore=true, Location=ResponseCacheLocation.None)]
[RequiresScreen("activity")]
public sealed class AccountActivityController(IAccountActivity activity) : ControllerBase
{
    [HttpGet("history")]
    public async Task<IActionResult> History([FromQuery, Required] string group,
        [FromQuery, StringLength(80)] string? cursor, CancellationToken ct)
        => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? Ok(await activity.HistoryAsync(id, group, cursor, ct)) : Unauthorized();

    [HttpGet]
    public async Task<IActionResult> List([FromQuery, Range(1,1000000)] int page=1, CancellationToken ct=default, [FromQuery,RegularExpression("^(films|favorites|watchlist|reviews)$")] string? group=null) =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? Ok(await activity.ListAsync(id, page, ct, group)) : Unauthorized();

    [HttpPost("opened/{movieId:guid}")]
    public async Task<IActionResult> Open(Guid movieId, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)) return Unauthorized();
        return await activity.RecordOpenAsync(id, movieId, ct) ? NoContent() : NotFound();
    }
}
