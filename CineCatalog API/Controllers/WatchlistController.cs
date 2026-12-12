using System.Security.Claims;
using CineCatalog_API.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineCatalog_API.Controllers;

[ApiController, Authorize, Route("api/watchlist")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequiresScreen("watchlist")]
public sealed class WatchlistController(IWatchlistService watchlist) : ControllerBase
{
    private bool TryUser(out Guid id) => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out id);

    [HttpGet]
    public async Task<IActionResult> List()
    {
        if (!TryUser(out var id)) return Unauthorized();
        return Ok(await watchlist.ListAsync(id));
    }

    [HttpPut("{movieId:guid}")]
    public async Task<IActionResult> Save(Guid movieId)
    {
        if (!TryUser(out var id)) return Unauthorized();
        await watchlist.SaveAsync(id, movieId);
        return NoContent();
    }

    [HttpDelete("{movieId:guid}")]
    public async Task<IActionResult> Remove(Guid movieId)
    {
        if (!TryUser(out var id)) return Unauthorized();
        await watchlist.RemoveAsync(id, movieId);
        return NoContent();
    }
}
