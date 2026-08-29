using CineCatalog_API.Domain.Exceptions;
using CineCatalog_API.Domain.ValueObjects;
using FluentAssertions;
using Xunit;

namespace CineCatalog.Tests.Domain;

public sealed class ReviewScoreTests
{
    [Fact]
    public void Type_ShouldBeReferenceTypeWithNoPublicConstructor()
    {
        typeof(ReviewScore).IsValueType.Should().BeFalse();
        typeof(ReviewScore).GetConstructors().Should().BeEmpty();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void From_ShouldAcceptBoundaryScores(int value)
    {
        ReviewScore.From(value).Value.Should().Be(value);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(6)]
    public void From_ShouldRejectScoresOutsideOneToFive(int value)
    {
        Action act = () => ReviewScore.From(value);

        act.Should().Throw<DomainValidationException>();
    }
}
