using System.Security.Claims;
using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.Ports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineCatalog_API.Controllers;

// Mantém a rota antiga para consumidores que ainda esperam a lista completa.
[ApiController, AllowAnonymous, Route("api/films/{id:guid}")]
public sealed class FilmPageController(IFilmPage page, ICatalogCache cache) : ControllerBase
{
    [HttpGet]
    public Task<MovieDetailResponse> Details(Guid id, CancellationToken ct) =>
        cache.ReadAsync(("film", id), TimeSpan.FromMinutes(2), () => page.DetailsAsync(id, ct), ct);

    [HttpGet("reviews"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<List<ReviewResponse>> Reviews(Guid id, CancellationToken ct, int number = 1) =>
        page.ReviewsAsync(id, Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
            ? userId : null, number, ct);
}
