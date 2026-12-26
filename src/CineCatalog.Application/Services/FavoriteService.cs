using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Interfaces;
using CineCatalog_API.Application.Mappings;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;

namespace CineCatalog_API.Application.Services;

public sealed class FavoriteService : IFavoriteService
{
    private readonly IFavoriteRepository _favoriteRepository;
    private readonly IMovieRepository _movieRepository;
    private readonly IUserRepository _userRepository;
    private readonly IReviewRepository _reviewRepository;
    private readonly IUnitOfWork _unitOfWork;

    public FavoriteService(
        IFavoriteRepository favoriteRepository,
        IMovieRepository movieRepository,
        IUserRepository userRepository,
        IReviewRepository reviewRepository,
        IUnitOfWork unitOfWork)
    {
        _favoriteRepository = favoriteRepository;
        _movieRepository = movieRepository;
        _userRepository = userRepository;
        _reviewRepository = reviewRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task AddAsync(Guid userId, Guid movieId)
    {
        if (await _userRepository.GetByIdAsync(userId) is null)
        {
            throw new NotFoundException("Usuário não encontrado.");
        }

        if (await _movieRepository.GetByIdAsync(movieId) is null)
        {
            throw new NotFoundException("Filme não encontrado.");
        }

        if (await _favoriteRepository.GetAsync(userId, movieId) is not null)
        {
            throw new ConflictException("Este filme já está na sua lista de favoritos.");
        }

        await _favoriteRepository.AddAsync(Favorite.Create(userId, movieId));
        await _unitOfWork.SaveChangesAsync();
    }

    public async Task RemoveAsync(Guid userId, Guid movieId)
    {
        var favorite = await _favoriteRepository.GetAsync(userId, movieId)
            ?? throw new NotFoundException("Este filme não está na sua lista de favoritos.");

        _favoriteRepository.Remove(favorite);
        await _unitOfWork.SaveChangesAsync();
    }

    public async Task<IEnumerable<MovieResponse>> GetUserFavoritesAsync(Guid userId)
    {
        if (await _userRepository.GetByIdAsync(userId) is null)
        {
            throw new NotFoundException("Usuário não encontrado.");
        }

        var responses = (await _favoriteRepository.GetUserFavoritesAsync(userId))
            .Select(EntityMapper.ToResponse)
            .ToList();
        if (responses.Count == 0) return responses;

        // A lista precisa da nota do titular, não do texto nem das demais avaliações.
        var reviewsByMovie = await _reviewRepository.RatingsAsync(userId, responses.Select(m => m.Id).ToArray());

        foreach (var movie in responses)
        {
            if (reviewsByMovie.TryGetValue(movie.Id, out var rating))
            {
                movie.CurrentUserReviewRating = rating;
            }
        }

        return responses;
    }
}
