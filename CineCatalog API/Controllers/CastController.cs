using CineCatalog_API.Application.Ports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;

namespace CineCatalog_API.Controllers;

[ApiController,Route("api/movies/{id:guid}/cast")]
public sealed class CastController(IMovieRepository movies,IExternalMovieCatalog catalog,IMemoryCache cache): ControllerBase
{
    [HttpGet,AllowAnonymous]
    public async Task<IActionResult> Read(Guid id)
    {
        var movie=await movies.GetByIdAsync(id);
        if(movie is null) return NotFound();
        if(movie.ExternalCatalogId is int external)
        {
            var credits=await cache.GetOrCreateAsync($"cast:{external}",entry=>{
                entry.AbsoluteExpirationRelativeToNow=TimeSpan.FromHours(6);
                return catalog.GetCastAsync(external);
            });
            if(credits?.Count>0) return Ok(credits);
        }
        return Ok(movie.Cast.Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries).Select(n=>new CastCredit(n,null,null)));
    }
}
