using CineCatalog_API.Application.Ports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineCatalog_API.Controllers;

[ApiController,Route("api/movies/{id:guid}/cast")]
public sealed class CastController(IMovieRepository movies,IExternalMovieCatalog catalog,ICatalogCache cache): ControllerBase
{
    [HttpGet,AllowAnonymous]
    public async Task<IActionResult> Read(Guid id)
    {
        var movie=await movies.GetByIdAsync(id);
        if(movie is null) return NotFound();
        if(movie.ExternalCatalogId is int external)
        {
            var credits = await cache.ReadAsync(("cast", external), TimeSpan.FromHours(6),
                () => catalog.GetCastAsync(external), HttpContext.RequestAborted, local: false);
            if(credits?.Count>0) return Ok(credits);
        }
        return Ok(movie.Cast.Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries).Select(n=>new CastCredit(n,null,null)));
    }
}
