using CineCatalog_API.Application.Ports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
namespace CineCatalog_API.Controllers;

[ApiController,Route("api/behavior"),AllowAnonymous,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class BehaviorController(IBehaviorSamples samples):ControllerBase {
    [HttpPost,RequestSizeLimit(1024),EnableRateLimiting("behavior")]
    public async Task<IActionResult> Record(BehaviorPoint point,CancellationToken ct){
        if(Request.Headers["X-Cine-Consent"]!="behavior-v1" || User.Identity?.IsAuthenticated==true) return BadRequest();
        if(point.Visit==Guid.Empty || point.Step is <1 or >80 || point.Seconds is <0 or >1800 ||
           point.Page is not ("home" or "catalog") || point.Device is not ("mobile" or "desktop") ||
           point.Action is not ("click" or "scroll") || point.X is <0 or >9 || point.Y is <0 or >9) return BadRequest();
        await samples.AppendAsync(point,ct);return NoContent();
    }
}
