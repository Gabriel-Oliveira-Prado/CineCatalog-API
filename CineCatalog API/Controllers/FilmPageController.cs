using System.Security.Claims;
using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.Ports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineCatalog_API.Controllers;

// Só a ficha pública pode ser compartilhada pelo cache.
[ApiController, AllowAnonymous, Route("api/films/{id:guid}")]
public sealed class FilmPageController(IFilmPage page, ICatalogCache cache) : ControllerBase
{
    [HttpGet]
    public Task<MovieDetailResponse> Details(Guid id, CancellationToken ct) =>
        cache.ReadAsync(("film", id), TimeSpan.FromMinutes(2), () => page.DetailsAsync(id, ct), ct);

    [HttpGet("reviews/{review:guid}"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ReviewResponse> Conversation(Guid id, Guid review, CancellationToken ct) =>
        page.ConversationAsync(id, review, ct);

    [HttpGet("reviews"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<ReviewPage> Reviews(Guid id, CancellationToken ct, [FromQuery] string? cursor = null) =>
        page.ReviewsAsync(id, Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
            ? userId : null, cursor, ct);
}
