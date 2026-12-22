using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.DTOs.Pagination;
using CineCatalog_API.Application.Interfaces;
using CineCatalog_API.Application.Exceptions;

namespace CineCatalog_API.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/[controller]")]
    public class MoviesController : ControllerBase
    {
        private readonly IMovieService _movieService;
        private readonly IMovieCatalogSyncService _movieCatalogSyncService;
        private readonly IValidator<MovieCreateRequest> _createValidator;
        private readonly IValidator<MovieUpdateRequest> _updateValidator;
        private readonly IValidator<ReviewCreateRequest> _reviewCreateValidator;
        private readonly IValidator<ReviewUpdateRequest> _reviewUpdateValidator;

        public MoviesController(
            IMovieService movieService,
            IMovieCatalogSyncService movieCatalogSyncService,
            IValidator<MovieCreateRequest> createValidator,
            IValidator<MovieUpdateRequest> updateValidator,
            IValidator<ReviewCreateRequest> reviewCreateValidator,
            IValidator<ReviewUpdateRequest> reviewUpdateValidator)
        {
            _movieService = movieService;
            _movieCatalogSyncService = movieCatalogSyncService;
            _createValidator = createValidator;
            _updateValidator = updateValidator;
            _reviewCreateValidator = reviewCreateValidator;
            _reviewUpdateValidator = reviewUpdateValidator;
        }

        /// <summary>
        /// Lista os filmes cadastrados com paginação, filtros e ordenação.
        /// </summary>
        [HttpGet]
        [AllowAnonymous]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(PagedResult<MovieResponse>))]
        public async Task<IActionResult> Get([FromQuery] MovieQueryParameters queryParams, [FromServices] ICatalogCache cache)
        {
            int[]? highlights = null;
            if (!string.IsNullOrWhiteSpace(queryParams.Search))
            {
                var term = string.Join(' ', queryParams.Search.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
                queryParams.Search = term;
                // Guarda apenas IDs públicos, nunca a página ou as avaliações de um usuário.
                var key = ("catalog-search", term.ToLowerInvariant());
                highlights = await cache.ReadAsync(key, TimeSpan.FromMinutes(10),
                    () => _movieCatalogSyncService.RefreshSearchAsync(term), HttpContext.RequestAborted, local: false);
            }

            if (queryParams.ProviderId is int providerId)
            {
                var platformKey = ("platform", providerId, queryParams.Search?.ToLowerInvariant());
                try
                {
                    await cache.ReadAsync(platformKey, TimeSpan.FromMinutes(10), async () =>
                    {
                        await _movieCatalogSyncService.RefreshPlatformAsync(providerId, highlights, HttpContext.RequestAborted);
                        return true;
                    }, HttpContext.RequestAborted, local: false);
                }
                catch (ExternalCatalogUnavailableException) { /* Usa as ofertas locais. */ }
            }

            var userId = TryGetCurrentUserId();
            var result = await _movieService.GetFilteredAndPaginatedAsync(queryParams, userId, highlights);
            return Ok(result);
        }

        [RequiresScreen("activity")]
        [HttpGet("me/reviews")]
        [Authorize]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(PagedResult<ReviewActivity>))]
        public async Task<IActionResult> GetMyReviewActivity([FromQuery] int page = 1)
        {
            if (TryGetCurrentUserId() is not Guid userId) return Unauthorized();
            return Ok(await _movieService.GetReviewActivityAsync(userId, page));
        }

        private Guid? TryGetCurrentUserId()
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return Guid.TryParse(userId, out var parsedUserId) ? parsedUserId : null;
        }

        /// <summary>
        /// Lê o ranking local atualizado em segundo plano, sem consultar o TMDB durante a requisição.
        /// </summary>
        [HttpGet("trending")]
        [AllowAnonymous]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<MovieResponse>))]
        public async Task<IActionResult> GetTrending([FromServices] IPopularCatalog popular,
            [FromServices] ICatalogCache cache, CancellationToken ct)
        {
            var result = await cache.ReadAsync("popular", TimeSpan.FromMinutes(2), () => popular.ReadAsync(ct), ct);
            return Ok(result);
        }

        /// <summary>
        /// Obtém os detalhes completos de um filme por ID, incluindo avaliações.
        /// </summary>
        [HttpGet("{id:guid}")]
        [AllowAnonymous]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(MovieDetailResponse))]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetById([FromRoute] Guid id)
        {
            var movie = await _movieService.GetByIdAsync(id);
            return Ok(movie);
        }

        /// <summary>
        /// Retorna as opções de assinatura, gratuidade, anúncios, aluguel e compra no Brasil.
        /// A consulta é adiada até esta rota ser chamada para não atrasar o carregamento do filme.
        /// </summary>
        [HttpGet("{id:guid}/streaming-platforms")]
        [AllowAnonymous]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(StreamingAvailabilityResponse))]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetStreamingPlatforms([FromRoute] Guid id,
            [FromServices] ICatalogCache cache, CancellationToken ct)
        {
            var availability = await cache.ReadAsync(("stream", id), TimeSpan.FromMinutes(10),
                () => _movieCatalogSyncService.GetStreamingAvailabilityAsync(id), ct, local: false);
            return Ok(availability);
        }

        /// <summary>
        /// Cadastra um novo filme no catálogo. (Requer Autenticação)
        /// </summary>
        [HttpPost]
        [Authorize, RequiresScreen("admin")]
        [ProducesResponseType(StatusCodes.Status201Created, Type = typeof(MovieDetailResponse))]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> Create([FromBody] MovieCreateRequest request)
        {
            var validationResult = await _createValidator.ValidateAsync(request);
            if (!validationResult.IsValid)
            {
                return BadRequest(validationResult.ToDictionary());
            }

            var response = await _movieService.CreateAsync(request);
            return CreatedAtAction(nameof(GetById), new { id = response.Id }, response);
        }

        /// <summary>
        /// Atualiza as informações de um filme cadastrado. (Requer Autenticação)
        /// </summary>
        [HttpPut("{id:guid}")]
        [Authorize, RequiresScreen("admin")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(MovieDetailResponse))]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Update([FromRoute] Guid id, [FromBody] MovieUpdateRequest request)
        {
            var validationResult = await _updateValidator.ValidateAsync(request);
            if (!validationResult.IsValid)
            {
                return BadRequest(validationResult.ToDictionary());
            }

            var response = await _movieService.UpdateAsync(id, request);
            return Ok(response);
        }

        /// <summary>
        /// Remove um filme do catálogo. (Requer Autenticação)
        /// </summary>
        [HttpDelete("{id:guid}")]
        [Authorize, RequiresScreen("admin")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> Delete([FromRoute] Guid id)
        {
            await _movieService.DeleteAsync(id);
            return NoContent();
        }

        /// <summary>
        /// Adiciona uma avaliação de nota/comentário para o filme. (Requer Autenticação)
        /// </summary>
        [HttpPost("{id:guid}/reviews")]
        [RequestSizeLimit(16 * 1024)] // Inclui a representação JSON escapada de até 2.000 caracteres.
        [Authorize]
        [ProducesResponseType(StatusCodes.Status201Created, Type = typeof(ReviewResponse))]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> AddReview([FromRoute] Guid id, [FromBody] ReviewCreateRequest request)
        {
            var validationResult = await _reviewCreateValidator.ValidateAsync(request);
            if (!validationResult.IsValid)
            {
                return BadRequest(validationResult.ToDictionary());
            }

            var userIdString = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userIdString) || !Guid.TryParse(userIdString, out Guid userId))
            {
                return Unauthorized("Usuário não autenticado ou inválido.");
            }

            var response = await _movieService.AddReviewAsync(id, userId, request);
            return CreatedAtAction(nameof(GetReviews), new { id = response.MovieId }, response);
        }

        // O endereço anterior também usa o contrato paginado, sem expor a coleção completa.
        [HttpGet("{id:guid}/reviews"), AllowAnonymous]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public Task<ReviewPage> GetReviews(Guid id, [FromServices] IFilmPage page,
            CancellationToken ct, [FromQuery] string? cursor = null) =>
            page.ReviewsAsync(id, Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
                ? userId : null, cursor, ct);

        /// <summary>
        /// Atualiza uma avaliação existente. Apenas o autor pode editar. (Requer Autenticação)
        /// </summary>
        [HttpPut("{id:guid}/reviews/{reviewId:guid}")]
        [RequestSizeLimit(16 * 1024)]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(ReviewResponse))]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> UpdateReview([FromRoute] Guid id, [FromRoute] Guid reviewId, [FromBody] ReviewUpdateRequest request)
        {
            var validationResult = await _reviewUpdateValidator.ValidateAsync(request);
            if (!validationResult.IsValid)
            {
                return BadRequest(validationResult.ToDictionary());
            }

            var userIdString = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userIdString) || !Guid.TryParse(userIdString, out Guid userId))
            {
                return Unauthorized("Usuário não autenticado ou inválido.");
            }

            var response = await _movieService.UpdateReviewAsync(id, reviewId, userId, request);
            return Ok(response);
        }

        /// <summary>
        /// Remove uma avaliação existente. Apenas o autor pode excluir. (Requer Autenticação)
        /// </summary>
        [HttpDelete("{id:guid}/reviews/{reviewId:guid}")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> DeleteReview([FromRoute] Guid id, [FromRoute] Guid reviewId)
        {
            var userIdString = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userIdString) || !Guid.TryParse(userIdString, out Guid userId))
            {
                return Unauthorized("Usuário não autenticado ou inválido.");
            }

            await _movieService.DeleteReviewAsync(id, reviewId, userId);
            return NoContent();
        }
    }
}
