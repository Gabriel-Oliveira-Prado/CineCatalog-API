using System.Security.Claims;
using CineCatalog_API.Application.Ports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineCatalog_API.Controllers;

// A consulta só aceita a identidade autenticada; não existe endpoint para alterar a própria permissão.
[ApiController,Route("api/screens"),AllowAnonymous,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class ScreensController(IScreenAccess access) : ControllerBase
{
    [HttpGet]
    public Task<List<ScreenAccess>> Get(CancellationToken ct) =>
        access.ForSessionAsync(Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out var id)?id:null,ct);
}
