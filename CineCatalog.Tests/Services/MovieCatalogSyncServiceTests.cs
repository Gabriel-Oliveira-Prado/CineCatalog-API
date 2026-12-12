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
            .Setup(repository => repository.GetImportCandidatesAsync(It.IsAny<IReadOnlyList<ExternalMovieReference>>()))
            .ReturnsAsync(Array.Empty<Movie>());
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
    public void Busca_combina_titulo_com_fama_sem_dar_prioridade_a_bastidores()
    {
        var original = new ExternalMovieReference(1, "Homem-Aranha", null, 40, 15000, "Spider-Man");
        var sequel = new ExternalMovieReference(2, "Homem-Aranha 2", null, 32, 13000);
        var special = new ExternalMovieReference(3, "Homem-Aranha: Making of", null, 1.1, 20);
        var popular = new ExternalMovieReference(4, "O Espetacular Homem-Aranha", null, 35, 13500);
        var unrelated = new ExternalMovieReference(5, "Outro título", null, 999, 50000);
        var results = new[] { special, popular, unrelated, sequel, original };
        results.OrderByDescending(item => MovieSearch.Score(item, "homemaranha"))
            .Select(item => item.Id).Should().Equal(1, 2, 4, 3, 5);
        MovieSearch.Score(original, "spiderman").Should().BePositive();
        var dubbed = original with { Title = "Toy Story: Um Mundo de Aventuras", OriginalTitle = "Toy Story" };
        MovieSearch.Score(dubbed, "toystory").Should().BeGreaterThan(
            MovieSearch.Score(sequel with { Title = "Toy Story 2" }, "toystory"));
        MovieSearch.TitleKey("Missão: Impossível").Should().Be("missaoimpossivel");
    }

    [Fact]
    public async Task Busca_importa_continuacao_mesmo_apos_o_limite_e_sem_duplicar_referencias()
    {
        var sequel = CreateDetails(99, "Filme 3", Array.Empty<string>());
        var reference = new ExternalMovieReference(sequel.Id, sequel.Title, sequel.PosterUrl);
        var results = Enumerable.Range(1, 22).Select(id =>
            new ExternalMovieReference(id, $"Filme: bastidores {id}", sequel.PosterUrl))
            .Append(reference).Append(reference).ToArray();
        _externalCatalog.Setup(catalog => catalog.SearchAsync("filme")).ReturnsAsync(results);
        _externalCatalog.Setup(catalog => catalog.GetDetailsAsync(sequel.Id)).ReturnsAsync(sequel);

        var highlights = await _service.RefreshSearchAsync("filme");

        highlights.Should().Equal(sequel.Id);
        _externalCatalog.Verify(catalog => catalog.GetDetailsAsync(sequel.Id), Times.Once);
        _externalCatalog.Verify(catalog => catalog.GetDetailsAsync(It.IsAny<int>()), Times.Exactly(20));
        _movieRepository.Verify(repository => repository.AddAsync(It.Is<Movie>(m => m.Title == sequel.Title)), Times.Once);
    }

    [Fact]
    public async Task Busca_sem_provedor_deixa_o_catalogo_local_disponivel()
    {
        _externalCatalog.Setup(catalog => catalog.SearchAsync("filme"))
            .ThrowsAsync(new CineCatalog_API.Application.Exceptions.ExternalCatalogUnavailableException("Indisponível"));
        (await _service.RefreshSearchAsync("filme")).Should().BeEmpty();
        _movieRepository.Verify(repository => repository.AddAsync(It.IsAny<Movie>()), Times.Never);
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
