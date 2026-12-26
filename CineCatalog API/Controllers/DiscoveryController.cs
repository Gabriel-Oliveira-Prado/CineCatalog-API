using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineCatalog_API.Controllers;

[ApiController, Route("api/movies")]
public sealed class DiscoveryController(MovieDiscoveryService discovery) : ControllerBase
{
    /// <summary>Sugere até seis filmes para o termo digitado.</summary>
    [HttpGet("suggestions"), AllowAnonymous]
    public Task<MoviePreview[]> Suggest([FromQuery, StringLength(200)] string q, CancellationToken ct) =>
        discovery.SuggestAsync(q, ct);

    /// <summary>Retorna o identificador local de um filme do catálogo externo.</summary>
    [HttpGet("external/{externalId:int:min(1)}"), AllowAnonymous]
    public Task<ResolvedMovie> Resolve(int externalId, CancellationToken ct) =>
        discovery.ResolveAsync(externalId, ct);

    /// <summary>Retorna a franquia ou 204 se não houver outros títulos.</summary>
    [HttpGet("{id:guid}/collection"), AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(MovieCollection), StatusCodes.Status200OK)]
    public async Task<ActionResult<MovieCollection>> Collection(Guid id, CancellationToken ct)
    {
        var series = await discovery.CollectionAsync(id, ct);
        return series is null ? NoContent() : Ok(series);
    }

    [HttpGet("{id:guid}/similar"), AllowAnonymous]
    public Task<SimilarMovies> Similar(Guid id, CancellationToken ct) =>
        discovery.SimilarAsync(id, ct);

    [HttpGet("platforms"), AllowAnonymous]
    public Task<IReadOnlyList<Platform>> Platforms(CancellationToken ct) =>
        discovery.PlatformsAsync(ct);

    /// <summary>Usa a conta da sessão, não um identificador fornecido pelo visitante.</summary>
    [HttpGet("recommendations"), Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<MovieResponse[]>> Recommendations(CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)) return Unauthorized();
        return await discovery.RecommendationsAsync(id, ct);
    }
}
