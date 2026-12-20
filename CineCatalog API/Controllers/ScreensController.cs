using System.Security.Claims;
using CineCatalog_API.Application.Ports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CineCatalog_API.Controllers;

// A consulta só aceita a identidade autenticada; não existe endpoint para alterar a própria permissão.
[ApiController,Route("api/screens"),AllowAnonymous,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class ScreensController(IScreenAccess access) : ControllerBase
{
    [HttpGet]
    public Task<List<ScreenAccess>> Get(CancellationToken ct) =>
        access.ForSessionAsync(Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out var id)?id:null,ct);
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequiresScreenAttribute(string key, bool team = false) : Attribute, IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext ctx)
    {
        if (!Guid.TryParse(ctx.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier),out var id))
        { ctx.Result=new UnauthorizedResult(); return; }
        var rules=ctx.HttpContext.RequestServices.GetRequiredService<IScreenAccess>();
        if (!await rules.AllowsAsync(id,key,ctx.HttpContext.RequestAborted)) { ctx.Result=new ForbidResult(); return; }
        if (key == "admin")
        {
            var level = await rules.LevelAsync(id,ctx.HttpContext.RequestAborted);
            if (level != CineCatalog_API.Domain.Entities.AccountLevel.Administrator &&
                !(team && level is CineCatalog_API.Domain.Entities.AccountLevel.Support or CineCatalog_API.Domain.Entities.AccountLevel.Moderator))
            { ctx.Result = new ForbidResult(); return; }
            ctx.HttpContext.RequestServices.GetRequiredService<CineCatalog_API.Application.Administration.AdminSession>().Authorize(id,level);
        }
    }
}
