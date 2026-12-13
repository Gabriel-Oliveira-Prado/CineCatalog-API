using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Interfaces;
using CineCatalog_API.Application.Mappings;
using CineCatalog_API.Application.Models;
using CineCatalog_API.Application.Ports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;

namespace CineCatalog_API.Controllers;

[ApiController, Route("api/movies")]
public sealed class DiscoveryController(IMovieRepository movies, IExternalMovieCatalog catalog,
    IMovieCatalogSyncService sync, IMemoryCache cache) : ControllerBase
{
    private sealed record Preview(string Id, string Title, string? ImageUrl, int ReleaseYear, bool Current = false);

    private static Preview FromExternal(ExternalMovieReference item, int? current = null) =>
        new($"external-{item.Id}", item.Title, item.PosterUrl,
            DateOnly.TryParse(item.ReleaseDate, out var date) ? date.Year : 0, item.Id == current);

    [HttpGet("suggestions"), AllowAnonymous]
    public async Task<IActionResult> Suggest([FromQuery, StringLength(200)] string q, CancellationToken ct)
    {
        var term = q.Trim();
        var key = MovieSearch.TitleKey(term);
        if (key.Length < 2) return Ok(Array.Empty<Preview>());
        var (local, _) = await movies.GetFilteredAndPaginatedAsync(term, null, null, null, null, null, 1, 6, "relevance", false);
        var known = local.Where(m => m.ExternalCatalogId.HasValue).ToDictionary(m => m.ExternalCatalogId!.Value);
        IReadOnlyList<ExternalMovieReference> remote = [];
        try
        {
            remote = await cache.GetOrCreateAsync(("suggestions", term.ToLowerInvariant()), entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(3);
                return catalog.SuggestAsync(term, ct);
            }) ?? [];
        }
        catch (ExternalCatalogUnavailableException) { /* Mantém a busca local. */ }

        var ranked = remote.DistinctBy(m => m.Id)
            .Select(m => (Movie: m, Score: MovieSearch.Score(m, key))).Where(p => p.Score > 0)
            .OrderByDescending(p => p.Score)
            .Select(p => known.TryGetValue(p.Movie.Id, out var m)
                ? new Preview(m.Id.ToString(), m.Title, m.ImageUrl, m.ReleaseYear)
                : FromExternal(p.Movie));
        // O repositório também devolve acertos por aproximação (Meilisearch).
        var localHits = local
            .OrderByDescending(m => MovieSearch.TitleKey(m.Title).Contains(key))
            .Select(m => new Preview(m.Id.ToString(), m.Title, m.ImageUrl, m.ReleaseYear));
        return Ok(ranked.Concat(localHits).DistinctBy(m => m.Id)
            .OrderByDescending(m => MovieSearch.TitleKey(m.Title) == key).Take(6));
    }

    [HttpGet("external/{externalId:int:min(1)}"), AllowAnonymous]
    public async Task<IActionResult> Resolve(int externalId) => Ok(new { id = await sync.ResolveAsync(externalId) });

    [HttpGet("{id:guid}/collection"), AllowAnonymous]
    public async Task<IActionResult> Collection(Guid id, CancellationToken ct)
    {
        var movie = await movies.GetByIdAsync(id);
        if (movie is null) return NotFound();
        if (movie.ExternalCatalogId is not int external) return NoContent();
        var series = await cache.GetOrCreateAsync(("collection", external), entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(6);
            return catalog.GetSeriesAsync(external, ct);
        });
        if (series is null || series.Parts.Count < 2) return NoContent();
        return Ok(new { series.Name, items = series.Parts.Select(m => FromExternal(m, external)) });
    }

    [HttpGet("platforms"), AllowAnonymous]
    public async Task<IActionResult> Platforms(CancellationToken ct) =>
        Ok(await cache.GetOrCreateAsync("streaming-providers", entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(12);
            return catalog.GetPlatformsAsync(ct);
        }));

    [HttpGet("recommendations"), Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Recommendations(CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)) return Unauthorized();
        return Ok((await movies.RecommendAsync(id, ct)).Select(EntityMapper.ToResponse));
    }
}
