using CineCatalog_API.Application.Models;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Application.Services;
using CineCatalog_API.Domain.Entities;
using FluentAssertions;
using Moq;
using Xunit;

namespace CineCatalog.Tests.Services;

public sealed class MovieCatalogSyncServiceTests
{
    private static readonly DateTime Now = new(2026, 8, 29, 12, 0, 0, DateTimeKind.Utc);

    private readonly Mock<IMovieRepository> _movieRepository = new();
    private readonly Mock<IGenreRepository> _genreRepository = new();
    private readonly Mock<IExternalMovieCatalog> _externalCatalog = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<IClock> _clock = new();
    private readonly MovieCatalogSyncService _service;

    public MovieCatalogSyncServiceTests()
    {
        _clock.SetupGet(clock => clock.UtcNow).Returns(Now);
        _movieRepository
            .Setup(repository => repository.GetByExternalCatalogIdAsync(It.IsAny<int>()))
            .ReturnsAsync((Movie?)null);
        _movieRepository
            .Setup(repository => repository.GetByTitleAsync(It.IsAny<string>()))
            .ReturnsAsync((Movie?)null);
        _genreRepository
            .Setup(repository => repository.GetByNameAsync(It.IsAny<string>()))
            .ReturnsAsync((Genre?)null);

        _service = new MovieCatalogSyncService(
            _movieRepository.Object,
            _genreRepository.Object,
            _externalCatalog.Object,
            _unitOfWork.Object,
            _clock.Object,
            new CatalogSyncPolicy());
    }

    [Fact]
    public async Task GetTrendingMoviesAsync_ShouldSkipInvalidItemWithoutAddingItsGenres()
    {
        var invalid = CreateDetails(101, title: string.Empty, genres: new[] { "Experimental" });
        var valid = CreateDetails(102, title: "Filme válido", genres: Array.Empty<string>());
        ArrangeTrending(invalid, valid);

        var result = await _service.GetTrendingMoviesAsync();

        result.Should().ContainSingle(movie => movie.Title == valid.Title);
        _genreRepository.Verify(repository => repository.AddAsync(It.IsAny<Genre>()), Times.Never);
        _movieRepository.Verify(repository => repository.AddAsync(
            It.Is<Movie>(movie => movie.ExternalCatalogId == valid.Id)), Times.Once);
        _unitOfWork.Verify(
            unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GetTrendingMoviesAsync_ShouldSkipItemWithInvalidExternalGenre()
    {
        var invalid = CreateDetails(151, "Filme com gênero inválido", new string[] { null! });
        ArrangeTrending(invalid);

        var result = await _service.GetTrendingMoviesAsync();

        result.Should().BeEmpty();
        _genreRepository.Verify(repository => repository.AddAsync(It.IsAny<Genre>()), Times.Never);
        _movieRepository.Verify(repository => repository.AddAsync(It.IsAny<Movie>()), Times.Never);
        _unitOfWork.Verify(
            unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GetTrendingMoviesAsync_ShouldPropagateMovieAddFailure()
    {
        var valid = CreateDetails(201, "Filme válido", Array.Empty<string>());
        ArrangeTrending(valid);
        _movieRepository
            .Setup(repository => repository.AddAsync(It.IsAny<Movie>()))
            .ThrowsAsync(new InvalidOperationException("add failed"));

        Func<Task> act = () => _service.GetTrendingMoviesAsync();

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("add failed");
        _unitOfWork.Verify(
            unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GetTrendingMoviesAsync_ShouldPropagateGenreAddFailure()
    {
        var valid = CreateDetails(251, "Filme válido", new[] { "Experimental" });
        ArrangeTrending(valid);
        _genreRepository
            .Setup(repository => repository.AddAsync(It.IsAny<Genre>()))
            .ThrowsAsync(new InvalidOperationException("genre add failed"));

        Func<Task> act = () => _service.GetTrendingMoviesAsync();

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("genre add failed");
        _movieRepository.Verify(
            repository => repository.AddAsync(It.IsAny<Movie>()),
            Times.Never);
        _unitOfWork.Verify(
            unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GetTrendingMoviesAsync_ShouldPropagateSaveFailure()
    {
        var valid = CreateDetails(301, "Filme válido", Array.Empty<string>());
        ArrangeTrending(valid);
        _unitOfWork
            .Setup(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("save failed"));

        Func<Task> act = () => _service.GetTrendingMoviesAsync();

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("save failed");
        _movieRepository.Verify(
            repository => repository.AddAsync(It.IsAny<Movie>()),
            Times.Once);
    }

    private void ArrangeTrending(params ExternalMovieDetails[] details)
    {
        IReadOnlyList<ExternalMovieReference> references = details
            .Select(detail => new ExternalMovieReference(detail.Id, detail.Title, detail.PosterUrl))
            .ToArray();

        _externalCatalog.Setup(catalog => catalog.GetTrendingAsync()).ReturnsAsync(references);
        _externalCatalog
            .Setup(catalog => catalog.GetDetailsAsync(It.IsAny<int>()))
            .ReturnsAsync((int id) => details.Single(detail => detail.Id == id));
    }

    private static ExternalMovieDetails CreateDetails(
        int id,
        string title,
        IReadOnlyList<string> genres)
    {
        return new ExternalMovieDetails(
            id,
            title,
            2024,
            120,
            "https://example.com/poster.jpg",
            null,
            "https://example.com/trailer",
            "Director Name",
            "Actor One, Actor Two",
            "Description",
            "A sufficiently complete synopsis",
            "12",
            genres);
    }
}
