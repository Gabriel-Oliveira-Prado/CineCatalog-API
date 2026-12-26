using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Interfaces;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Application.Services;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Domain.ValueObjects;
using CineCatalog_API.Infrastructure.Catalog;
using FluentAssertions;
using Moq;
using Xunit;

namespace CineCatalog.Tests.Services;

public sealed class MovieDiscoveryTests
{
    private readonly Mock<IMovieRepository> movies = new(MockBehavior.Strict);
    private readonly Mock<IExternalMovieCatalog> remote = new(MockBehavior.Strict);

    private static Movie ImportedMovie()
    {
        var data = MovieMetadata.ForManual("Horizonte", "Drama", "Um novo começo.", "Direção",
            "Ana, Paulo", 2020, 110, "12", "https://example.org/poster", null,
            "https://example.org/trailer", 2026);
        return Movie.ImportFromExternal(Guid.NewGuid(), 42, data,
            [Genre.Create(Guid.NewGuid(), "Drama")], DateTime.UtcNow);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Sugestoes_preservam_o_id_local_com_ou_sem_provedor(bool available)
    {
        using var cache = new CatalogCache();
        var film = ImportedMovie();
        movies.Setup(m => m.GetFilteredAndPaginatedAsync("Horizonte", null, null, null, null, null,
            1, 6, "relevance", false, null, null, null))
            .ReturnsAsync(((IReadOnlyList<Movie>)new[] { film }, 1));
        var request = remote.Setup(r => r.SuggestAsync("Horizonte", default));
        if (available)
            request.ReturnsAsync(new[] { new ExternalMovieReference(42, "Horizonte", null) });
        else
            request.ThrowsAsync(new ExternalCatalogUnavailableException("Sem conexão"));

        var service = new MovieDiscoveryService(movies.Object, remote.Object, Mock.Of<IMovieCatalogSyncService>(), cache);
        var results = await service.SuggestAsync("  Horizonte  ", default);
        results.Should().ContainSingle().Which.Id.Should().Be(film.Id.ToString());
    }

    [Fact]
    public async Task Creditos_indisponiveis_preservam_elenco_e_nao_impedem_nova_consulta()
    {
        using var cache = new CatalogCache();
        var film = ImportedMovie();
        movies.Setup(m => m.GetByIdAsync(film.Id)).ReturnsAsync(film);
        remote.SetupSequence(r => r.GetFilmCreditsAsync(42))
            .ThrowsAsync(new ExternalCatalogUnavailableException("Sem conexão"))
            .ReturnsAsync(new FilmCredits([], ["Ana", "João"]));
        var service = new MovieCreditsService(movies.Object, remote.Object, cache);

        var fallback = await service.ReadAsync(film.Id, default);
        fallback.Cast.Select(person => person.Name).Should().Equal("Ana", "Paulo");
        var refreshed = await service.ReadAsync(film.Id, default);
        refreshed.Directors.Should().Equal("Ana", "João");
        refreshed.Cast.Should().BeEquivalentTo(fallback.Cast);
    }
}
