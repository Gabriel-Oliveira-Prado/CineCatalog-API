using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Application.Services;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Domain.ValueObjects;
using FluentAssertions;
using Moq;
using Xunit;

namespace CineCatalog.Tests.Services;

public sealed class MovieServiceTests
{
    private static readonly DateTime Now = new(2026, 8, 29, 12, 0, 0, DateTimeKind.Utc);

    private readonly Mock<IMovieRepository> _movieRepository = new();
    private readonly Mock<IGenreRepository> _genreRepository = new();
    private readonly Mock<IReviewRepository> _reviewRepository = new();
    private readonly Mock<IUserRepository> _userRepository = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<IClock> _clock = new();
    private readonly MovieService _service;

    public MovieServiceTests()
    {
        _clock.SetupGet(clock => clock.UtcNow).Returns(Now);
        _service = new MovieService(
            _movieRepository.Object,
            _genreRepository.Object,
            _reviewRepository.Object,
            _userRepository.Object,
            _unitOfWork.Object,
            _clock.Object);
    }

    [Fact]
    public async Task Pagina_compartilhada_nao_repassa_a_nota_pessoal_a_outro_visitante()
    {
        using var cache = new CineCatalog_API.Infrastructure.Catalog.CatalogCache();
        var service = new MovieService(_movieRepository.Object, _genreRepository.Object, _reviewRepository.Object,
            _userRepository.Object, _unitOfWork.Object, _clock.Object, cache);
        var query = new MovieQueryParameters();
        var movie = CreateMovie(Guid.NewGuid());
        var viewer = Guid.NewGuid();
        _movieRepository.Setup(r => r.GetFilteredAndPaginatedAsync(null, null, null, null, null, null,
                query.PageNumber, query.PageSize, query.SortBy, query.IsDescending, null, null, null))
            .ReturnsAsync(((IReadOnlyList<Movie>)new[] { movie }, 1));
        _reviewRepository.Setup(r => r.RatingsAsync(viewer, It.IsAny<Guid[]>()))
            .ReturnsAsync(new Dictionary<Guid, int> { [movie.Id] = 5 });
        _reviewRepository.Setup(r => r.RatingsAsync(It.Is<Guid>(id => id != viewer), It.IsAny<Guid[]>()))
            .ReturnsAsync(new Dictionary<Guid, int> { [movie.Id] = 2 });

        var first = await service.GetFilteredAndPaginatedAsync(query, viewer);
        var second = await service.GetFilteredAndPaginatedAsync(query, Guid.NewGuid());
        var anonymous = await service.GetFilteredAndPaginatedAsync(query);
        first.Items.Single().CurrentUserReviewRating.Should().Be(5);
        second.Items.Single().CurrentUserReviewRating.Should().Be(2);
        anonymous.Items.Single().CurrentUserReviewRating.Should().BeNull();
        cache.Stats.Misses.Should().Be(1);
        cache.Stats.Hits.Should().Be(2);
    }

    [Fact]
    public async Task AddReviewAsync_ShouldAddReviewAndUpdateMovieRating_WhenValid()
    {
        var movieId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var previousReviewerId = Guid.NewGuid();
        var user = CreateUser(userId, "Reviewer");
        var movie = CreateMovie(movieId);
        movie.AddReview(
            Guid.NewGuid(),
            previousReviewerId,
            ReviewScore.From(4),
            "Muito bom",
            Now.AddHours(-1));

        var request = new ReviewCreateRequest
        {
            Rating = 5,
            Comment = "Incrível!"
        };

        _userRepository.Setup(repository => repository.GetByIdAsync(userId)).ReturnsAsync(user);
        _movieRepository.Setup(repository => repository.ForReviewAsync(movieId, userId, null)).ReturnsAsync(movie);

        var result = await _service.AddReviewAsync(movieId, userId, request);

        result.Rating.Should().Be(request.Rating);
        result.Comment.Should().Be(request.Comment);
        result.UserName.Should().Be(user.Name);
        movie.AverageRating.Should().Be(4.5);
        movie.ReviewsCount.Should().Be(2);
        movie.Reviews.Should().ContainSingle(review =>
            review.UserId == userId
            && review.Rating == ReviewScore.From(request.Rating));
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AddReviewAsync_ShouldThrowConflictException_WhenUserHasAlreadyReviewedMovie()
    {
        var movieId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var user = CreateUser(userId);
        var movie = CreateMovie(movieId);
        movie.AddReview(Guid.NewGuid(), userId, ReviewScore.From(3), null, Now.AddHours(-1));

        _userRepository.Setup(repository => repository.GetByIdAsync(userId)).ReturnsAsync(user);
        _movieRepository.Setup(repository => repository.ForReviewAsync(movieId, userId, null)).ReturnsAsync(movie);

        Func<Task> act = () => _service.AddReviewAsync(
            movieId,
            userId,
            new ReviewCreateRequest { Rating = 5, Comment = "Outra avaliação" });

        await act.Should().ThrowAsync<ConflictException>()
            .WithMessage("Você já avaliou este filme anteriormente.");
        movie.Reviews.Should().HaveCount(1);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AddReviewAsync_ShouldThrowNotFoundException_WhenMovieDoesNotExist()
    {
        var movieId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        _userRepository
            .Setup(repository => repository.GetByIdAsync(userId))
            .ReturnsAsync(CreateUser(userId));
        _movieRepository
            .Setup(repository => repository.ForReviewAsync(movieId, userId, null))
            .ReturnsAsync((Movie?)null);

        Func<Task> act = () => _service.AddReviewAsync(
            movieId,
            userId,
            new ReviewCreateRequest { Rating = 4 });

        await act.Should().ThrowAsync<NotFoundException>()
            .WithMessage("Filme não encontrado.");
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private static User CreateUser(Guid id, string name = "Test User")
    {
        return User.Register(
            id,
            name,
            EmailAddress.Create($"{id:N}@example.com"),
            "hashed-password",
            Now.AddDays(-30));
    }

    private static Movie CreateMovie(Guid id)
    {
        var genre = Genre.Create(Guid.NewGuid(), "Drama");
        var metadata = MovieMetadata.ForManual(
            "Movie Title",
            "Description",
            "A sufficiently complete synopsis",
            "Director Name",
            "Actor One, Actor Two",
            2024,
            120,
            "14",
            "https://example.com/poster.jpg",
            null,
            "https://example.com/trailer",
            Now.Year);

        return Movie.CreateManual(
            id,
            metadata,
            new[] { genre },
            StreamingCatalog.Empty,
            Now.AddDays(-1));
    }
}
