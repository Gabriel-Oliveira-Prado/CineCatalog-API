using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Interfaces;
using CineCatalog_API.Application.Mappings;
using CineCatalog_API.Application.Models;
using CineCatalog_API.Application.Ports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineCatalog_API.Controllers;

[ApiController, Route("api/movies")]
public sealed class DiscoveryController(IMovieRepository movies, IExternalMovieCatalog catalog,
    IMovieCatalogSyncService sync, ICatalogCache cache) : ControllerBase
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
            remote = await cache.ReadAsync(("suggestions", term.ToLowerInvariant()), TimeSpan.FromMinutes(3),
                () => catalog.SuggestAsync(term, ct), ct, local: false);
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
    public async Task<IActionResult> Resolve(int externalId) =>
        Ok(new { id = await cache.ReadAsync(("external", externalId), TimeSpan.FromMinutes(2),
            () => sync.ResolveAsync(externalId), HttpContext.RequestAborted) });

    [HttpGet("{id:guid}/collection"), AllowAnonymous]
    public async Task<IActionResult> Collection(Guid id, CancellationToken ct)
    {
        var movie = await movies.GetByIdAsync(id);
        if (movie is null) return NotFound();
        if (movie.ExternalCatalogId is not int external) return NoContent();
        var series = await cache.ReadAsync(("collection", external), TimeSpan.FromHours(6),
            () => catalog.GetSeriesAsync(external, ct), ct, local: false);
        if (series is null || series.Parts.Count < 2) return NoContent();
        return Ok(new { series.Name, items = series.Parts.Select(m => FromExternal(m, external)) });
    }

    [HttpGet("{id:guid}/similar"), AllowAnonymous]
    public async Task<IActionResult> Similar(Guid id, CancellationToken ct)
    {
        var movie = await movies.GetByIdAsync(id);
        if (movie is null) return NotFound();
        if (movie.ExternalCatalogId is int external)
        {
            try
            {
                var related = await cache.ReadAsync(("similar", external), TimeSpan.FromHours(6),
                    async () => (await catalog.SimilarAsync(external, ct)).ToArray(), ct, local:false);
                if (related.Length != 0) return Ok(new { items = related.Select(m => FromExternal(m)) });
            }
            catch (ExternalCatalogUnavailableException) { /* O acervo local continua disponível. */ }
        }
        var items = (await movies.SimilarAsync(id, ct)).Select(m =>
            new Preview(m.Id.ToString(),m.Title,m.ImageUrl,m.ReleaseYear));
        return Ok(new { items });
    }

    [HttpGet("platforms"), AllowAnonymous]
    public async Task<IActionResult> Platforms(CancellationToken ct) =>
        Ok(await cache.ReadAsync("streaming-providers", TimeSpan.FromHours(12),
            () => catalog.GetPlatformsAsync(ct), ct, local: false));

    [HttpGet("recommendations"), Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Recommendations(CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)) return Unauthorized();
        return Ok((await movies.RecommendAsync(id, ct)).Select(EntityMapper.ToResponse));
    }
}
