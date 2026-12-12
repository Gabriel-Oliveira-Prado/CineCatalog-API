using System.Security.Claims;
using CineCatalog_API.Application.Services;
using System.ComponentModel.DataAnnotations;
using CineCatalog_API.Application.Ports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineCatalog_API.Controllers;

[ApiController, Route("api/profiles"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ProfilesController(ISocialProfiles profiles) : ControllerBase
{
    // A identidade vem exclusivamente da sessão: o corpo não escolhe a conta a editar.
    [HttpPut("me/appearance"), Authorize, RequiresScreen("profile"), RequestSizeLimit(160_000)]
    public async Task<IActionResult> Personalize(EditAppearance edit, [FromServices] ProfileAppearanceService service, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)) return Unauthorized();
        return Ok(await service.SaveAsync(id, edit, ct));
    }

    [HttpGet("{id:guid}/avatar/{version:guid}"), AllowAnonymous]
    public async Task<IActionResult> Avatar(Guid id, Guid version, [FromServices] IProfilePhotoStore store, CancellationToken ct)
    {
        var png = await store.ReadAsync(id, version, ct);
        return png is null ? NotFound() : File(png,"image/png");
    }

    [HttpGet("{id:guid}"), AllowAnonymous]
    public async Task<IActionResult> Get(Guid id, [FromQuery, Range(1, 1000000)] int favoritesPage = 1,
        [FromQuery, Range(1, 1000000)] int reviewsPage = 1, [FromQuery, Range(1,5)] int? stars = null, CancellationToken ct = default)
    {
        var result = await profiles.ReadAsync(id, favoritesPage, reviewsPage, ct, stars);
        return result is null ? NotFound() : Ok(result);
    }

}
