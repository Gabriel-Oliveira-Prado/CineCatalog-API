using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Application.Services;
using CineCatalog_API.Domain.Entities;
using FluentAssertions;
using Moq;
using Xunit;

namespace CineCatalog.Tests.Services;

public sealed class GenreServiceTests
{
    private readonly Mock<IGenreRepository> _genreRepository = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly GenreService _service;

    public GenreServiceTests()
    {
        _service = new GenreService(_genreRepository.Object, _unitOfWork.Object);
    }

    [Fact]
    public async Task CreateAsync_ShouldUseTrimmedNameForDuplicateCheck()
    {
        var existing = Genre.Create(Guid.NewGuid(), "Drama");
        _genreRepository
            .Setup(repository => repository.GetByNameAsync("Drama"))
            .ReturnsAsync(existing);

        Func<Task> act = () => _service.CreateAsync(new GenreCreateRequest { Name = "  Drama  " });

        await act.Should().ThrowAsync<ConflictException>()
            .WithMessage("O gênero 'Drama' já está cadastrado.");
        _genreRepository.Verify(repository => repository.GetByNameAsync("Drama"), Times.Once);
        _genreRepository.Verify(repository => repository.AddAsync(It.IsAny<Genre>()), Times.Never);
        _unitOfWork.Verify(
            unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_ShouldUseTrimmedNameForDuplicateCheck()
    {
        var genreId = Guid.NewGuid();
        var genre = Genre.Create(genreId, "Ação");
        var duplicate = Genre.Create(Guid.NewGuid(), "Drama");
        _genreRepository.Setup(repository => repository.GetByIdAsync(genreId)).ReturnsAsync(genre);
        _genreRepository.Setup(repository => repository.GetByNameAsync("Drama")).ReturnsAsync(duplicate);

        Func<Task> act = () => _service.UpdateAsync(
            genreId,
            new GenreUpdateRequest { Name = "  Drama  " });

        await act.Should().ThrowAsync<ConflictException>()
            .WithMessage("Já existe outro gênero cadastrado com o nome 'Drama'.");
        genre.Name.Should().Be("Ação");
        _genreRepository.Verify(repository => repository.GetByNameAsync("Drama"), Times.Once);
        _unitOfWork.Verify(
            unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task DeleteAsync_ShouldThrowConflict_WhenGenreIsOnlyGenreForAnyMovie()
    {
        var genreId = Guid.NewGuid();
        var genre = Genre.Create(genreId, "Drama");
        _genreRepository.Setup(repository => repository.GetByIdAsync(genreId)).ReturnsAsync(genre);
        _genreRepository
            .Setup(repository => repository.IsOnlyGenreForAnyMovieAsync(genreId))
            .ReturnsAsync(true);

        Func<Task> act = () => _service.DeleteAsync(genreId);

        await act.Should().ThrowAsync<ConflictException>()
            .WithMessage("O gênero não pode ser excluído porque é o único gênero de pelo menos um filme.");
        _genreRepository.Verify(repository => repository.Remove(It.IsAny<Genre>()), Times.Never);
        _unitOfWork.Verify(
            unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }
}
