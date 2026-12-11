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
        [FromQuery, Range(1, 1000000)] int reviewsPage = 1, [FromQuery, Range(1,5)] int? stars = null, CancellationToken ct = default)
    {
        var result = await profiles.ReadAsync(id, favoritesPage, reviewsPage, ct, stars);
        return result is null ? NotFound() : Ok(result);
    }

}
