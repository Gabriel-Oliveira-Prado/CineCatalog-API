using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.DTOs.Pagination;
using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Interfaces;
using CineCatalog_API.Application.Mappings;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Domain.Exceptions;
using CineCatalog_API.Domain.ValueObjects;

namespace CineCatalog_API.Application.Services;

public sealed class MovieService : IMovieService
{
    private readonly IMovieRepository _movieRepository;
    private readonly IGenreRepository _genreRepository;
    private readonly IReviewRepository _reviewRepository;
    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly ICatalogCache? _cache;

    public MovieService(
        IMovieRepository movieRepository,
        IGenreRepository genreRepository,
        IReviewRepository reviewRepository,
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        IClock clock, ICatalogCache? cache = null)
    {
        _movieRepository = movieRepository;
        _genreRepository = genreRepository;
        _reviewRepository = reviewRepository;
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _cache = cache;
    }

    public async Task<MovieDetailResponse> CreateAsync(MovieCreateRequest request)
    {
        var now = _clock.UtcNow;
        var genres = await ResolveGenresAsync(request.GenreIds);
        var movie = Movie.CreateManual(
            Guid.NewGuid(),
            ToMetadata(request, now.Year),
            genres,
            StreamingPlatformsJson.ToDomain(request.StreamingPlatforms),
            now);

        await _movieRepository.AddAsync(movie);
        await _unitOfWork.SaveChangesAsync();
        return EntityMapper.ToDetailResponse(movie);
    }

    public async Task<PagedResult<MovieResponse>> GetFilteredAndPaginatedAsync(
        MovieQueryParameters queryParams,
        Guid? userId = null,
        int[]? highlights = null)
    {
        var q = queryParams;
        async Task<PagedResult<MovieResponse>> LoadPage()
        {
            var (movies, total) = await _movieRepository.GetFilteredAndPaginatedAsync(
                q.Search, q.Genre, q.Director, q.ReleaseYear, q.MinRating, q.MinDuration, q.PageNumber,
                q.PageSize, q.SortBy, q.IsDescending, highlights, q.ProviderId, q.Grade);
            return new(movies.Select(EntityMapper.ToResponse).ToList(), total, q.PageNumber, q.PageSize);
        }

        var key = (q.Search, q.Genre, q.Director, q.ReleaseYear, q.MinRating, q.MinDuration, q.PageNumber,
            q.PageSize, q.SortBy, q.IsDescending, q.ProviderId, q.Grade, string.Join(",", highlights ?? []));
        var result = _cache is null ? await LoadPage()
            : await _cache.ReadAsync(key, TimeSpan.FromSeconds(60), LoadPage);
        if (userId is not Guid viewer || !result.Items.Any()) return result;

        // A página compartilhada é pública. As notas pessoais são aplicadas apenas em cópias.
        var ratings = await _reviewRepository.RatingsAsync(viewer, result.Items.Select(m => m.Id).ToArray());
        var personal = result.Items.Select(m => ratings.TryGetValue(m.Id, out var rating) ? m.WithRating(rating) : m);
        return new(personal.ToList(), result.TotalCount, result.PageNumber, result.PageSize);
    }

    public async Task<MovieDetailResponse> GetByIdAsync(Guid id)
    {
        return EntityMapper.ToDetailResponse(await GetRequiredMovieWithDetailsAsync(id));
    }

    public async Task<MovieDetailResponse> UpdateAsync(Guid id, MovieUpdateRequest request)
    {
        var movie = await GetRequiredMovieWithDetailsAsync(id);
        var now = _clock.UtcNow;
        movie.UpdateDetails(
            ToMetadata(request, now.Year, movie.BackdropUrl),
            await ResolveGenresAsync(request.GenreIds),
            StreamingPlatformsJson.ToDomain(request.StreamingPlatforms),
            now);

        await _unitOfWork.SaveChangesAsync();
        return EntityMapper.ToDetailResponse(movie);
    }

    public async Task DeleteAsync(Guid id)
    {
        var movie = await _movieRepository.GetByIdAsync(id)
            ?? throw new NotFoundException("Filme não encontrado.");

        _movieRepository.Remove(movie);
        await _unitOfWork.SaveChangesAsync();
    }

    public async Task<ReviewResponse> AddReviewAsync(
        Guid movieId,
        Guid userId,
        ReviewCreateRequest request)
    {
        var user = await _userRepository.GetByIdAsync(userId)
            ?? throw new NotFoundException("Usuário não encontrado.");
        var movie = await _movieRepository.ForReviewAsync(movieId, userId, null)
            ?? throw new NotFoundException("Filme não encontrado.");

        try
        {
            var review = movie.AddReview(
                Guid.NewGuid(),
                userId,
                ReviewScore.From(request.Rating),
                request.Comment,
                _clock.UtcNow, request.HasSpoiler);
            if (request.MentionId is Guid target && (await _userRepository.GetByIdAsync(target))?.IsActive != true)
                throw new NotFoundException("Perfil não encontrado.");
            review.SetMention(request.MentionId);

            await _unitOfWork.SaveChangesAsync();
            return EntityMapper.ToResponse(review, user);
        }
        catch (DuplicateReviewException exception)
        {
            throw new ConflictException(exception.Message);
        }
    }

    public async Task<ReviewResponse> UpdateReviewAsync(
        Guid movieId,
        Guid reviewId,
        Guid userId,
        ReviewUpdateRequest request)
    {
        var movie = await _movieRepository.ForReviewAsync(movieId, userId, reviewId)
            ?? throw new NotFoundException("Filme não encontrado.");

        try
        {
            var review = movie.EditReview(
                reviewId,
                userId,
                ReviewScore.From(request.Rating),
                request.Comment,
                _clock.UtcNow, request.HasSpoiler);
            if (request.MentionId is Guid target && (await _userRepository.GetByIdAsync(target))?.IsActive != true)
                throw new NotFoundException("Perfil não encontrado.");
            review.SetMention(request.MentionId);

            await _unitOfWork.SaveChangesAsync();
            return EntityMapper.ToResponse(review);
        }
        catch (ReviewNotFoundDomainException exception)
        {
            throw new NotFoundException(exception.Message);
        }
        catch (ReviewOwnershipException)
        {
            throw new ForbiddenException("Você só pode editar suas próprias avaliações.");
        }
    }

    public async Task DeleteReviewAsync(Guid movieId, Guid reviewId, Guid userId)
    {
        var movie = await _movieRepository.ForReviewAsync(movieId, userId, reviewId)
            ?? throw new NotFoundException("Filme não encontrado.");

        try
        {
            movie.RemoveReview(reviewId, userId, _clock.UtcNow);
            await _unitOfWork.SaveChangesAsync();
        }
        catch (ReviewNotFoundDomainException exception)
        {
            throw new NotFoundException(exception.Message);
        }
        catch (ReviewOwnershipException)
        {
            throw new ForbiddenException("Você só pode excluir suas próprias avaliações.");
        }
    }

    public Task<PagedResult<ReviewActivity>> GetReviewActivityAsync(Guid userId, int page)
    {
        const int size = 12;
        if (page < 1 || page > int.MaxValue / size)
            throw new BadRequestException("Página de atividade inválida.");
        return _reviewRepository.GetActivityAsync(userId, page, size);
    }

    private async Task<Movie> GetRequiredMovieWithDetailsAsync(Guid id)
    {
        return await _movieRepository.GetByIdWithDetailsAsync(id)
            ?? throw new NotFoundException("Filme não encontrado.");
    }

    private async Task<IReadOnlyList<Genre>> ResolveGenresAsync(IEnumerable<Guid> genreIds)
    {
        var genres = new List<Genre>();
        foreach (var genreId in genreIds.Distinct())
        {
            var genre = await _genreRepository.GetByIdAsync(genreId);
            if (genre is null)
            {
                throw new BadRequestException($"O gênero com o ID '{genreId}' não foi encontrado.");
            }

            genres.Add(genre);
        }

        return genres;
    }

    private static MovieMetadata ToMetadata(MovieCreateRequest request, int currentYear)
    {
        return MovieMetadata.ForManual(
            request.Title,
            request.Description,
            request.Synopsis,
            request.Director,
            request.Cast,
            request.ReleaseYear,
            request.DurationMinutes,
            request.Rating,
            request.ImageUrl,
            backdropUrl: null,
            request.TrailerUrl,
            currentYear);
    }

    private static MovieMetadata ToMetadata(MovieUpdateRequest request, int currentYear, string? backdropUrl)
    {
        return MovieMetadata.ForManual(
            request.Title,
            request.Description,
            request.Synopsis,
            request.Director,
            request.Cast,
            request.ReleaseYear,
            request.DurationMinutes,
            request.Rating,
            request.ImageUrl,
            backdropUrl,
            request.TrailerUrl,
            currentYear);
    }
}
