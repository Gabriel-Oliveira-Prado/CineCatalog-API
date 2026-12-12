using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.Validators;
using FluentAssertions;
using Xunit;

namespace CineCatalog.Tests.Domain;

public sealed class InputValidatorTests
{
    [Fact]
    public void Comentarios_seguem_as_mesmas_regras_na_criacao_e_edicao()
    {
        var create = new ReviewCreateRequestValidator();
        var update = new ReviewUpdateRequestValidator();
        foreach (var (text, valid) in new[] {
            ("  \n\t", false), ("\u200b ", false), ("texto\0", false),
            (new string('a', 2001), false), (new string('a', 2000), true),
            ("D'Artagnan\n<b>Ótimo</b>", true) })
        {
            create.Validate(new ReviewCreateRequest { Comment = text, Rating = 4 }).IsValid.Should().Be(valid);
            update.Validate(new ReviewUpdateRequest { Comment = text, Rating = 4 }).IsValid.Should().Be(valid);
        }
    }

    [Fact]
    public void ProfileValidator_ShouldLimitEmailToDomainMaximum()
    {
        var validator = new UserUpdateProfileRequestValidator();
        var accepted = validator.Validate(new UserUpdateProfileRequest
        {
            Name = "Valid User",
            Email = CreateEmailWithLength(250)
        });
        var rejected = validator.Validate(new UserUpdateProfileRequest
        {
            Name = "Valid User",
            Email = CreateEmailWithLength(251)
        });

        accepted.IsValid.Should().BeTrue();
        rejected.Errors.Should().Contain(error =>
            error.PropertyName == nameof(UserUpdateProfileRequest.Email)
            && error.ErrorMessage.Contains("250", StringComparison.Ordinal));
    }

    [Fact]
    public void MovieValidator_ShouldUseUtcYearBoundary()
    {
        var maximumReleaseYear = DateTime.UtcNow.Year + 5;
        var validator = new MovieCreateRequestValidator();
        var accepted = validator.Validate(CreateMovieRequest(maximumReleaseYear));
        var rejected = validator.Validate(CreateMovieRequest(maximumReleaseYear + 1));

        accepted.IsValid.Should().BeTrue();
        rejected.Errors.Should().Contain(error => error.PropertyName == nameof(MovieCreateRequest.ReleaseYear));
    }

    private static string CreateEmailWithLength(int length)
    {
        const string suffix = "@example.com";
        return new string('a', length - suffix.Length) + suffix;
    }

    private static MovieCreateRequest CreateMovieRequest(int releaseYear)
    {
        return new MovieCreateRequest
        {
            Title = "Movie",
            Description = "Description",
            Synopsis = "Synopsis",
            Director = "Director",
            Cast = "Cast",
            ReleaseYear = releaseYear,
            DurationMinutes = 120,
            Rating = "14",
            ImageUrl = "https://example.com/poster.jpg",
            TrailerUrl = "https://example.com/trailer",
            StreamingPlatforms = "[]",
            GenreIds = new List<Guid> { Guid.NewGuid() }
        };
    }
}
