using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.Validators;
using FluentAssertions;
using Xunit;

namespace CineCatalog.Tests.Domain;

public sealed class InputValidatorTests
{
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
