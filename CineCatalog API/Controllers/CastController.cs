using CineCatalog_API.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineCatalog_API.Controllers;

[ApiController, Route("api/movies/{id:guid}/cast")]
public sealed class CastController(MovieCreditsService credits) : ControllerBase
{
    /// <summary>Entrega o elenco ou, com includeDirection=true, o elenco e a lista de diretores.</summary>
    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> Read(Guid id, [FromQuery] bool includeDirection, CancellationToken ct)
    {
        var result = await credits.ReadAsync(id, ct);
        return includeDirection ? Ok(result) : Ok(result.Cast);
    }
}
