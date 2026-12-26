using System.Security.Claims;
using CineCatalog_API.Application.Administration;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CineCatalog_API.Controllers;

/// <summary>Valida a permissão no servidor, independentemente de o menu estar visível no navegador.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequiresScreenAttribute(string key, bool team = false) : Attribute, IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var http = context.HttpContext;
        if (!Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
        {
            context.Result = new UnauthorizedResult();
            return;
        }

        var access = http.RequestServices.GetRequiredService<IScreenAccess>();
        if (!await access.AllowsAsync(id, key, http.RequestAborted))
        {
            context.Result = new ForbidResult();
            return;
        }

        if (key != "admin") return;

        // Acesso de equipe não libera os comandos exclusivos de administrador.
        var level = await access.LevelAsync(id, http.RequestAborted);
        var staffAllowed = team && level is AccountLevel.Support or AccountLevel.Moderator;
        if (level != AccountLevel.Administrator && !staffAllowed)
        {
            context.Result = new ForbidResult();
            return;
        }

        http.RequestServices.GetRequiredService<AdminSession>().Authorize(id, level);
    }
}
