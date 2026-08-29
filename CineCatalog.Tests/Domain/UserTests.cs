using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Domain.Exceptions;
using CineCatalog_API.Domain.ValueObjects;
using FluentAssertions;
using Xunit;

namespace CineCatalog.Tests.Domain;

public sealed class UserTests
{
    private static readonly DateTime Now = new(2026, 8, 29, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void RevokeSession_ShouldClearSessionAndMakeItInactive()
    {
        var user = CreateUser();
        const string tokenHash = "stored-refresh-token-hash";
        user.StartSession(tokenHash, Now.AddDays(7), Now);

        user.HasActiveSession(tokenHash, Now.AddMinutes(1)).Should().BeTrue();

        user.RevokeSession(Now.AddMinutes(2));

        user.SessionTokenHash.Should().BeNull();
        user.SessionExpiresAt.Should().BeNull();
        user.UpdatedAt.Should().Be(Now.AddMinutes(2));
        user.HasActiveSession(tokenHash, Now.AddMinutes(3)).Should().BeFalse();
    }

    [Fact]
    public void ChangePassword_ShouldRevokeExistingSession()
    {
        var user = CreateUser();
        user.StartSession("old-session-hash", Now.AddDays(7), Now);

        user.ChangePassword("new-password-hash", Now.AddMinutes(1));

        user.PasswordHash.Should().Be("new-password-hash");
        user.SessionTokenHash.Should().BeNull();
        user.SessionExpiresAt.Should().BeNull();
    }

    [Fact]
    public void HasActiveSession_ShouldRejectWrongHashAndExpiredSession()
    {
        var user = CreateUser();
        user.StartSession("expected-token-hash", Now.AddMinutes(10), Now);

        user.HasActiveSession("different-token-hash", Now.AddMinutes(1)).Should().BeFalse();
        user.HasActiveSession("expected-token-hash", Now.AddMinutes(10)).Should().BeFalse();
    }

    [Fact]
    public void UpdateProfile_ShouldKeepStateUnchanged_WhenAvatarIsInvalid()
    {
        var user = CreateUser();
        var originalName = user.Name;
        var originalEmail = user.Email;
        var originalUpdatedAt = user.UpdatedAt;

        Action act = () => user.UpdateProfile(
            "Changed Name",
            EmailAddress.Create("changed@example.com"),
            "ftp://example.com/avatar.png",
            Now);

        act.Should().Throw<DomainValidationException>();
        user.Name.Should().Be(originalName);
        user.Email.Should().Be(originalEmail);
        user.AvatarUrl.Should().BeNull();
        user.UpdatedAt.Should().Be(originalUpdatedAt);
    }

    [Fact]
    public void RevokeSession_ShouldKeepSessionUnchanged_WhenTimestampIsNotUtc()
    {
        var user = CreateUser();
        const string tokenHash = "stored-refresh-token-hash";
        user.StartSession(tokenHash, Now.AddDays(7), Now);
        var originalUpdatedAt = user.UpdatedAt;
        var localTime = DateTime.SpecifyKind(Now.AddMinutes(1), DateTimeKind.Local);

        Action act = () => user.RevokeSession(localTime);

        act.Should().Throw<DomainValidationException>();
        user.SessionTokenHash.Should().Be(tokenHash);
        user.SessionExpiresAt.Should().Be(Now.AddDays(7));
        user.UpdatedAt.Should().Be(originalUpdatedAt);
        user.HasActiveSession(tokenHash, Now.AddMinutes(2)).Should().BeTrue();
    }

    [Fact]
    public void Collections_ShouldExposeReadOnlyWrappersInsteadOfBackingLists()
    {
        var user = CreateUser();

        user.Reviews.Should().NotBeOfType<List<Review>>();
        user.Favorites.Should().NotBeOfType<List<Favorite>>();

        Action clearReviews = () => ((ICollection<Review>)user.Reviews).Clear();
        Action clearFavorites = () => ((ICollection<Favorite>)user.Favorites).Clear();

        clearReviews.Should().Throw<NotSupportedException>();
        clearFavorites.Should().Throw<NotSupportedException>();
    }

    private static User CreateUser()
    {
        return User.Register(
            Guid.NewGuid(),
            "Domain User",
            EmailAddress.Create("domain.user@example.com"),
            "password-hash",
            Now.AddDays(-30));
    }
}
