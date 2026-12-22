using CineCatalog_API.Application.Ports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineCatalog_API.Controllers;

[ApiController,Route("api/movies/{id:guid}/cast")]
public sealed class CastController(IMovieRepository movies,IExternalMovieCatalog catalog,ICatalogCache cache): ControllerBase
{
    [HttpGet,AllowAnonymous]
    public async Task<IActionResult> Read(Guid id, [FromQuery] bool includeDirection = false)
    {
        var movie=await movies.GetByIdAsync(id);
        if(movie is null) return NotFound();
        FilmCredits? credits = null;
        if (movie.ExternalCatalogId is int external)
            credits = await cache.ReadAsync(("credits", external), TimeSpan.FromHours(6),
                () => catalog.GetFilmCreditsAsync(external), HttpContext.RequestAborted, local: false);

        var cast = credits?.Cast.Count > 0 ? credits.Cast :
            movie.Cast.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(n => new CastCredit(n, null, null)).ToArray();
        return includeDirection ? Ok(new FilmCredits(cast, credits?.Directors ?? [])) : Ok(cast);
    }
}
