using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Application.Services;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Domain.ValueObjects;
using FluentAssertions;
using Moq;
using Xunit;

namespace CineCatalog.Tests.Services;

public sealed class FavoriteServiceTests
{
    private static readonly DateTime Now = new(2026, 8, 29, 12, 0, 0, DateTimeKind.Utc);

    private readonly Mock<IFavoriteRepository> _favoriteRepository = new();
    private readonly Mock<IMovieRepository> _movieRepository = new();
    private readonly Mock<IUserRepository> _userRepository = new();
    private readonly Mock<IReviewRepository> _reviewRepository = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly FavoriteService _service;

    public FavoriteServiceTests()
    {
        _service = new FavoriteService(
            _favoriteRepository.Object,
            _movieRepository.Object,
            _userRepository.Object,
            _reviewRepository.Object,
            _unitOfWork.Object);
    }

    [Fact]
    public async Task AddAsync_ShouldAddFavorite_WhenValid()
    {
        var userId = Guid.NewGuid();
        var movieId = Guid.NewGuid();

        _userRepository.Setup(repository => repository.GetByIdAsync(userId)).ReturnsAsync(CreateUser(userId));
        _movieRepository.Setup(repository => repository.GetByIdAsync(movieId)).ReturnsAsync(CreateMovie(movieId));
        _favoriteRepository
            .Setup(repository => repository.GetAsync(userId, movieId))
            .ReturnsAsync((Favorite?)null);

        await _service.AddAsync(userId, movieId);

        _favoriteRepository.Verify(repository => repository.AddAsync(It.Is<Favorite>(favorite =>
            favorite.UserId == userId && favorite.MovieId == movieId)), Times.Once);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AddAsync_ShouldThrowConflictException_WhenAlreadyFavorited()
    {
        var userId = Guid.NewGuid();
        var movieId = Guid.NewGuid();

        _userRepository.Setup(repository => repository.GetByIdAsync(userId)).ReturnsAsync(CreateUser(userId));
        _movieRepository.Setup(repository => repository.GetByIdAsync(movieId)).ReturnsAsync(CreateMovie(movieId));
        _favoriteRepository
            .Setup(repository => repository.GetAsync(userId, movieId))
            .ReturnsAsync(Favorite.Create(userId, movieId));

        Func<Task> act = () => _service.AddAsync(userId, movieId);

        await act.Should().ThrowAsync<ConflictException>()
            .WithMessage("Este filme já está na sua lista de favoritos.");
        _favoriteRepository.Verify(repository => repository.AddAsync(It.IsAny<Favorite>()), Times.Never);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AddAsync_ShouldThrowNotFoundException_WhenMovieDoesNotExist()
    {
        var userId = Guid.NewGuid();
        var movieId = Guid.NewGuid();

        _userRepository.Setup(repository => repository.GetByIdAsync(userId)).ReturnsAsync(CreateUser(userId));
        _movieRepository.Setup(repository => repository.GetByIdAsync(movieId)).ReturnsAsync((Movie?)null);

        Func<Task> act = () => _service.AddAsync(userId, movieId);

        await act.Should().ThrowAsync<NotFoundException>()
            .WithMessage("Filme não encontrado.");
        _favoriteRepository.Verify(repository => repository.AddAsync(It.IsAny<Favorite>()), Times.Never);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Favoritos_buscam_apenas_as_notas_da_lista_e_preservam_filmes_sem_nota()
    {
        var owner = Guid.NewGuid();
        var rated = CreateMovie(Guid.NewGuid());
        var other = CreateMovie(Guid.NewGuid());
        _userRepository.Setup(r => r.GetByIdAsync(owner)).ReturnsAsync(CreateUser(owner));
        _favoriteRepository.Setup(r => r.GetUserFavoritesAsync(owner)).ReturnsAsync(new[] { rated, other });
        _reviewRepository.Setup(r => r.RatingsAsync(owner, It.Is<Guid[]>(ids =>
                ids.Length == 2 && ids[0] == rated.Id && ids[1] == other.Id)))
            .ReturnsAsync(new Dictionary<Guid, int> { [rated.Id] = 5 });

        var results = (await _service.GetUserFavoritesAsync(owner)).ToArray();

        results[0].CurrentUserReviewRating.Should().Be(5);
        results[1].CurrentUserReviewRating.Should().BeNull();
    }

    [Fact]
    public async Task Favoritos_vazios_nao_consultam_avaliacoes()
    {
        var owner = Guid.NewGuid();
        _userRepository.Setup(r => r.GetByIdAsync(owner)).ReturnsAsync(CreateUser(owner));
        _favoriteRepository.Setup(r => r.GetUserFavoritesAsync(owner)).ReturnsAsync(Array.Empty<Movie>());
        (await _service.GetUserFavoritesAsync(owner)).Should().BeEmpty();
        _reviewRepository.VerifyNoOtherCalls();
    }

    private static User CreateUser(Guid id)
    {
        return User.Register(
            id,
            "Favorite User",
            EmailAddress.Create($"{id:N}@example.com"),
            "hashed-password",
            Now);
    }

    private static Movie CreateMovie(Guid id)
    {
        var metadata = MovieMetadata.ForManual(
            "Favorite Movie",
            "Description",
            "A sufficiently complete synopsis",
            "Director Name",
            "Actor One",
            2024,
            100,
            "Livre",
            "https://example.com/poster.jpg",
            null,
            string.Empty,
            Now.Year);

        return Movie.CreateManual(
            id,
            metadata,
            new[] { Genre.Create(Guid.NewGuid(), "Drama") },
            StreamingCatalog.Empty,
            Now);
    }
}
