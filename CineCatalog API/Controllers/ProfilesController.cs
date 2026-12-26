using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Application.Services;
using CineCatalog_API.Contracts.Profiles;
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

    /// <summary>Atualiza a capa; pixels nulos indicam remoção. O cliente recebe apenas a versão para consultar a imagem.</summary>
    [HttpPut("me/cover"), Authorize, RequiresScreen("profile"), RequestSizeLimit(610_000)]
    public async Task<IActionResult> Cover(SetProfileCoverRequest input, [FromServices] IProfileCoverStore store, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)) return Unauthorized();
        var version = await store.WriteAsync(id, ProfileAppearanceService.EncodeCover(input.Pixels), ct);
        return Ok(new { coverVersion = version });
    }

    [HttpGet("{id:guid}/cover/{version:guid}"), AllowAnonymous]
    public async Task<IActionResult> Cover(Guid id, Guid version, [FromServices] IProfileCoverStore store, CancellationToken ct)
    {
        var png = await store.ReadAsync(id, version, ct);
        return png is null ? NotFound() : File(png, "image/png");
    }

    [HttpPut("me/preferences"), Authorize, RequiresScreen("preferences")]
    public async Task<IActionResult> Preferences(SetFavoritesVisibilityRequest input, [FromServices] ProfileAppearanceService service)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)) return Unauthorized();
        await service.SetVisibilityAsync(id, input.ShareFavorites);
        return NoContent();
    }

    [HttpGet("{id:guid}/avatar/{version:guid}"), AllowAnonymous]
    public async Task<IActionResult> Avatar(Guid id, Guid version, [FromServices] IProfilePhotoStore store, CancellationToken ct)
    {
        var png = await store.ReadAsync(id, version, ct);
        return png is null ? NotFound() : File(png, "image/png");
    }

    [HttpPut("me/recommendations"), Authorize, RequiresScreen("profile"), RequestSizeLimit(2_048)]
    public async Task<IActionResult> Recommend(SetRecommendationsRequest model, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)) return Unauthorized();
        await profiles.RecommendAsync(id, model.MovieIds, ct);
        return NoContent();
    }

    /// <summary>Consulta o próprio perfil, incluindo os favoritos privados. O filtro grade prevalece sobre o antigo stars.</summary>
    [HttpGet("me"), Authorize, RequiresScreen("profile")]
    public async Task<IActionResult> Mine([FromQuery, Range(1, 1_000_000)] int favoritesPage = 1,
        [FromQuery, Range(1, 1_000_000)] int reviewsPage = 1,
        [FromQuery, Range(1, 6)] int? stars = null,
        CancellationToken ct = default,
        [FromQuery, Range(1, 6)] int? grade = null)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)) return Unauthorized();
        var result = await profiles.ReadAsync(id, favoritesPage, reviewsPage, ct, grade ?? stars, own: true);
        return result is null ? Unauthorized() : Ok(result);
    }

    [HttpGet("{id:guid}/lists/{listId:guid}"), AllowAnonymous]
    public async Task<IActionResult> PublicList(Guid id, Guid listId, [FromQuery, Range(1, 1_000_000)] int page = 1,
        CancellationToken ct = default) => Ok(await profiles.PublicListAsync(id, listId, page, ct));

    [HttpGet("{id:guid}/comments"), AllowAnonymous]
    public Task<CommentPage> Comments(Guid id, [FromQuery, Range(1, 1_000_000)] int page = 1, CancellationToken ct = default,
        [FromQuery] bool oldest = false) => profiles.CommentsAsync(id, page, ct, oldest);

    /// <summary>Consulta somente os dados públicos do perfil indicado na rota.</summary>
    [HttpGet("{id:guid}"), AllowAnonymous]
    public async Task<IActionResult> Get(Guid id, [FromQuery, Range(1, 1_000_000)] int favoritesPage = 1,
        [FromQuery, Range(1, 1_000_000)] int reviewsPage = 1,
        [FromQuery, Range(1, 6)] int? stars = null,
        CancellationToken ct = default,
        [FromQuery, Range(1, 6)] int? grade = null)
    {
        var result = await profiles.ReadAsync(id, favoritesPage, reviewsPage, ct, grade ?? stars);
        return result is null ? NotFound() : Ok(result);
    }
}
