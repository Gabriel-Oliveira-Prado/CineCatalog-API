using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Domain.Exceptions;
using CineCatalog_API.Domain.ValueObjects;
using FluentAssertions;
using Xunit;

namespace CineCatalog.Tests.Domain;

public sealed class MovieAggregateTests
{
    private static readonly DateTime Now = new(2026, 8, 29, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void AddReview_ShouldRejectSecondReviewFromSameUser()
    {
        var movie = CreateMovie();
        var userId = Guid.NewGuid();
        movie.AddReview(Guid.NewGuid(), userId, ReviewScore.From(4), "Boa", Now.AddMinutes(1));

        Action act = () => movie.AddReview(
            Guid.NewGuid(),
            userId,
            ReviewScore.From(5),
            "Ainda melhor",
            Now.AddMinutes(2));

        act.Should().Throw<DuplicateReviewException>();
        movie.Reviews.Should().ContainSingle();
        movie.ReviewsCount.Should().Be(1);
        movie.AverageRating.Should().Be(4);
    }

    [Fact]
    public void EditAndRemoveReview_ShouldRejectActorWhoIsNotTheAuthor()
    {
        var movie = CreateMovie();
        var authorId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var review = movie.AddReview(
            Guid.NewGuid(),
            authorId,
            ReviewScore.From(4),
            "Comentário original",
            Now.AddMinutes(1));

        Action edit = () => movie.EditReview(
            review.Id,
            otherUserId,
            ReviewScore.From(1),
            "Alteração indevida",
            Now.AddMinutes(2));
        Action remove = () => movie.RemoveReview(review.Id, otherUserId, Now.AddMinutes(2));

        edit.Should().Throw<ReviewOwnershipException>();
        remove.Should().Throw<ReviewOwnershipException>();
        review.Rating.Should().Be(ReviewScore.From(4));
        review.Comment.Should().Be("Comentário original");
        movie.Reviews.Should().ContainSingle();
        movie.AverageRating.Should().Be(4);
    }

    [Fact]
    public void ReviewSummary_ShouldRemainConsistent_AfterAddEditAndRemove()
    {
        var movie = CreateMovie();
        var firstAuthorId = Guid.NewGuid();
        var secondAuthorId = Guid.NewGuid();
        var firstReview = movie.AddReview(
            Guid.NewGuid(),
            firstAuthorId,
            ReviewScore.From(5),
            null,
            Now.AddMinutes(1));
        var secondReview = movie.AddReview(
            Guid.NewGuid(),
            secondAuthorId,
            ReviewScore.From(4),
            null,
            Now.AddMinutes(2));

        movie.ReviewsCount.Should().Be(2);
        movie.AverageRating.Should().Be(4.5);

        movie.EditReview(
            firstReview.Id,
            firstAuthorId,
            ReviewScore.From(3),
            "Revista",
            Now.AddMinutes(3));

        movie.ReviewsCount.Should().Be(2);
        movie.AverageRating.Should().Be(3.5);

        movie.RemoveReview(secondReview.Id, secondAuthorId, Now.AddMinutes(4));

        movie.ReviewsCount.Should().Be(1);
        movie.AverageRating.Should().Be(3);

        movie.RemoveReview(firstReview.Id, firstAuthorId, Now.AddMinutes(5));

        movie.ReviewsCount.Should().Be(0);
        movie.AverageRating.Should().Be(0);
    }

    [Fact]
    public void CreateManual_ShouldRequireAtLeastOneGenre()
    {
        Action act = () => Movie.CreateManual(
            Guid.NewGuid(),
            CreateMetadata(),
            Array.Empty<Genre>(),
            StreamingCatalog.Empty,
            Now);

        act.Should().Throw<DomainValidationException>();
    }

    [Fact]
    public void EditReview_ShouldKeepAggregateUnchanged_WhenCommentIsInvalid()
    {
        var movie = CreateMovie();
        var authorId = Guid.NewGuid();
        var review = movie.AddReview(
            Guid.NewGuid(),
            authorId,
            ReviewScore.From(4),
            "Original comment",
            Now.AddMinutes(1));
        var updatedAt = movie.UpdatedAt;

        Action act = () => movie.EditReview(
            review.Id,
            authorId,
            ReviewScore.From(1),
            "   ",
            Now.AddMinutes(2));

        act.Should().Throw<DomainValidationException>();
        review.Rating.Should().Be(ReviewScore.From(4));
        review.Comment.Should().Be("Original comment");
        review.UpdatedAt.Should().BeNull();
        movie.AverageRating.Should().Be(4);
        movie.ReviewsCount.Should().Be(1);
        movie.UpdatedAt.Should().Be(updatedAt);
    }

    [Fact]
    public void UpdateDetails_ShouldKeepAggregateUnchanged_WhenGenresAreInvalid()
    {
        var movie = CreateMovie();
        var originalGenreIds = movie.Genres.Select(genre => genre.Id).ToArray();
        var originalStreamingCatalog = movie.StreamingCatalog;
        var originalUpdatedAt = movie.UpdatedAt;
        var replacementCatalog = StreamingCatalog.Create(new[]
        {
            StreamingOffer.Create(8, "Streaming", "Subscription", "https://example.com/watch", null)
        });

        Action act = () => movie.UpdateDetails(
            CreateMetadata("Changed title"),
            Array.Empty<Genre>(),
            replacementCatalog,
            Now.AddMinutes(1));

        act.Should().Throw<DomainValidationException>();
        movie.Title.Should().Be("Domain Movie");
        movie.Genres.Select(genre => genre.Id).Should().Equal(originalGenreIds);
        movie.StreamingCatalog.Should().BeSameAs(originalStreamingCatalog);
        movie.UpdatedAt.Should().Be(originalUpdatedAt);
    }

    [Fact]
    public void UpdateDetails_ShouldKeepAggregateUnchanged_WhenTimestampIsNotUtc()
    {
        var movie = CreateMovie();
        var originalGenreIds = movie.Genres.Select(genre => genre.Id).ToArray();
        var originalUpdatedAt = movie.UpdatedAt;
        var localTime = DateTime.SpecifyKind(Now.AddMinutes(1), DateTimeKind.Local);

        Action act = () => movie.UpdateDetails(
            CreateMetadata("Changed title"),
            new[] { Genre.Create(Guid.NewGuid(), "Comedy") },
            StreamingCatalog.Empty,
            localTime);

        act.Should().Throw<DomainValidationException>();
        movie.Title.Should().Be("Domain Movie");
        movie.Genres.Select(genre => genre.Id).Should().Equal(originalGenreIds);
        movie.UpdatedAt.Should().Be(originalUpdatedAt);
    }

    [Fact]
    public void AddReview_ShouldKeepAggregateUnchanged_WhenTimestampIsNotUtc()
    {
        var movie = CreateMovie();
        var originalUpdatedAt = movie.UpdatedAt;
        var localTime = DateTime.SpecifyKind(Now.AddMinutes(1), DateTimeKind.Local);

        Action act = () => movie.AddReview(
            Guid.NewGuid(),
            Guid.NewGuid(),
            ReviewScore.From(5),
            null,
            localTime);

        act.Should().Throw<DomainValidationException>();
        movie.Reviews.Should().BeEmpty();
        movie.ReviewsCount.Should().Be(0);
        movie.AverageRating.Should().Be(0);
        movie.UpdatedAt.Should().Be(originalUpdatedAt);
    }

    [Fact]
    public void AddReview_ShouldRejectNullScoreWithoutChangingAggregate()
    {
        var movie = CreateMovie();
        var originalUpdatedAt = movie.UpdatedAt;

        Action act = () => movie.AddReview(
            Guid.NewGuid(),
            Guid.NewGuid(),
            null!,
            null,
            Now.AddMinutes(1));

        act.Should().Throw<DomainValidationException>();
        movie.Reviews.Should().BeEmpty();
        movie.ReviewsCount.Should().Be(0);
        movie.AverageRating.Should().Be(0);
        movie.UpdatedAt.Should().Be(originalUpdatedAt);
    }

    [Fact]
    public void Collections_ShouldExposeReadOnlyWrappersInsteadOfBackingLists()
    {
        var movie = CreateMovie();
        movie.AddReview(
            Guid.NewGuid(),
            Guid.NewGuid(),
            ReviewScore.From(5),
            null,
            Now.AddMinutes(1));

        movie.Genres.Should().NotBeOfType<List<Genre>>();
        movie.Reviews.Should().NotBeOfType<List<Review>>();
        movie.Favorites.Should().NotBeOfType<List<Favorite>>();

        Action clearGenres = () => ((ICollection<Genre>)movie.Genres).Clear();
        Action clearReviews = () => ((ICollection<Review>)movie.Reviews).Clear();

        clearGenres.Should().Throw<NotSupportedException>();
        clearReviews.Should().Throw<NotSupportedException>();
        movie.Genres.Should().ContainSingle();
        movie.Reviews.Should().ContainSingle();
        movie.ReviewsCount.Should().Be(1);
        movie.AverageRating.Should().Be(5);
    }

    private static Movie CreateMovie()
    {
        return Movie.CreateManual(
            Guid.NewGuid(),
            CreateMetadata(),
            new[] { Genre.Create(Guid.NewGuid(), "Drama") },
            StreamingCatalog.Empty,
            Now);
    }

    private static MovieMetadata CreateMetadata(string title = "Domain Movie")
    {
        return MovieMetadata.ForManual(
            title,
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
    }
}
