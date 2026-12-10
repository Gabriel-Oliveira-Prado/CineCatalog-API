using System.ComponentModel.DataAnnotations;
using CineCatalog_API.Application.Ports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineCatalog_API.Controllers;

[ApiController, Route("api/profiles"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ProfilesController(ISocialProfiles profiles) : ControllerBase
{
    [HttpGet("{id:guid}"), AllowAnonymous]
    public async Task<IActionResult> Get(Guid id, [FromQuery, Range(1, 1000000)] int favoritesPage = 1,
        [FromQuery, Range(1, 1000000)] int reviewsPage = 1, CancellationToken ct = default)
    {
        var result = await profiles.ReadAsync(id, favoritesPage, reviewsPage, ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet, Authorize]
    public async Task<IActionResult> Search([FromQuery, Required, StringLength(60)] string name,
        [FromQuery, Range(1, 1000000)] int page = 1, CancellationToken ct = default) =>
        name.Trim().Length < 2 ? BadRequest("Informe pelo menos duas letras.") : Ok(await profiles.FindAsync(name.Trim(), page, ct));
}
