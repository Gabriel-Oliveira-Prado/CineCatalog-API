using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Models;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Application.Services;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Domain.ValueObjects;
using FluentAssertions;
using Moq;
using Xunit;

namespace CineCatalog.Tests.Services;

public sealed class AuthServiceTests
{
    private static readonly DateTime Now = new(2026, 8, 29, 12, 0, 0, DateTimeKind.Utc);
    private const double RefreshTokenDurationDays = 7;

    private readonly Mock<IUserRepository> _userRepository = new();
    private readonly Mock<IReviewRepository> _reviewRepository = new();
    private readonly Mock<IMovieRepository> _movieRepository = new();
    private readonly Mock<IPasswordHasher> _passwordHasher = new();
    private readonly Mock<IAccessTokenIssuer> _accessTokenIssuer = new();
    private readonly Mock<IRefreshTokenGenerator> _refreshTokenGenerator = new();
    private readonly Mock<ITokenDigest> _tokenDigest = new();
    private readonly Mock<IClock> _clock = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly AuthService _service;

    public AuthServiceTests()
    {
        _clock.SetupGet(clock => clock.UtcNow).Returns(Now);
        _service = new AuthService(
            _userRepository.Object,
            _reviewRepository.Object,
            _movieRepository.Object,
            _passwordHasher.Object,
            _accessTokenIssuer.Object,
            _refreshTokenGenerator.Object,
            _tokenDigest.Object,
            _clock.Object,
            _unitOfWork.Object,
            new AuthSessionOptions { RefreshTokenDurationDays = RefreshTokenDurationDays });
    }

    [Fact]
    public async Task UpdateProfile_ShouldRejectAnotherUsersName()
    {
        var user = CreateUser();
        _userRepository.Setup(x=>x.GetByIdAsync(user.Id)).ReturnsAsync(user);
        _userRepository.Setup(x=>x.IsNameTakenAsync("Já usado",user.Id)).ReturnsAsync(true);
        var change = () => _service.UpdateProfileAsync(user.Id,new UserUpdateProfileRequest {Name="Já usado",Email=user.Email.Value});
        await change.Should().ThrowAsync<ConflictException>();
        _unitOfWork.Verify(x=>x.SaveChangesAsync(It.IsAny<CancellationToken>()),Times.Never);
    }

    [Fact]
    public async Task RefreshTokenAsync_ShouldRotateTokenAndPersistOnlyHash()
    {
        const string oldRefreshToken = "old-refresh-token";
        const string newRefreshToken = "new-refresh-token";
        const string oldHash = "old-token-hash";
        const string newHash = "new-token-hash";
        var user = CreateUser();
        user.StartSession(oldHash, Now.AddDays(1), Now.AddHours(-1));

        _tokenDigest.Setup(digest => digest.Hash(oldRefreshToken)).Returns(oldHash);
        _tokenDigest.Setup(digest => digest.Hash(newRefreshToken)).Returns(newHash);
        _userRepository.Setup(repository => repository.GetBySessionTokenHashAsync(oldHash)).ReturnsAsync(user);
        _refreshTokenGenerator.Setup(generator => generator.Generate()).Returns(newRefreshToken);
        _accessTokenIssuer
            .Setup(issuer => issuer.Issue(user, Now))
            .Returns(new IssuedAccessToken("new-access-token", Now.AddMinutes(15)));

        var result = await _service.RefreshTokenAsync(oldRefreshToken);

        result.AccessToken.Should().Be("new-access-token");
        result.RefreshToken.Should().Be(newRefreshToken);
        result.RefreshTokenExpiresAt.Should().Be(Now.AddDays(RefreshTokenDurationDays));
        user.SessionTokenHash.Should().Be(newHash);
        user.SessionTokenHash.Should().NotBe(newRefreshToken);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RefreshTokenAsync_ShouldRejectExpiredSession()
    {
        const string refreshToken = "expired-refresh-token";
        const string tokenHash = "expired-token-hash";
        var user = CreateUser();
        user.StartSession(tokenHash, Now.AddSeconds(-1), Now.AddDays(-1));

        _tokenDigest.Setup(digest => digest.Hash(refreshToken)).Returns(tokenHash);
        _userRepository.Setup(repository => repository.GetBySessionTokenHashAsync(tokenHash)).ReturnsAsync(user);

        Func<Task> act = () => _service.RefreshTokenAsync(refreshToken);

        await act.Should().ThrowAsync<UnauthorizedException>();
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RefreshTokenAsync_ShouldNotPersistRotatedSession_WhenAccessTokenIssuanceFails()
    {
        const string oldRefreshToken = "old-refresh-token";
        const string newRefreshToken = "new-refresh-token";
        const string oldHash = "old-token-hash";
        const string newHash = "new-token-hash";
        var user = CreateUser();
        user.StartSession(oldHash, Now.AddDays(1), Now.AddHours(-1));

        _tokenDigest.Setup(digest => digest.Hash(oldRefreshToken)).Returns(oldHash);
        _tokenDigest.Setup(digest => digest.Hash(newRefreshToken)).Returns(newHash);
        _userRepository.Setup(repository => repository.GetBySessionTokenHashAsync(oldHash)).ReturnsAsync(user);
        _refreshTokenGenerator.Setup(generator => generator.Generate()).Returns(newRefreshToken);
        _accessTokenIssuer
            .Setup(issuer => issuer.Issue(user, Now))
            .Throws(new InvalidOperationException("Token issuance failed."));

        Func<Task> act = () => _service.RefreshTokenAsync(oldRefreshToken);

        await act.Should().ThrowAsync<InvalidOperationException>();
        user.SessionTokenHash.Should().Be(newHash);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RevokeSessionAsync_ShouldClearRefreshToken()
    {
        const string refreshToken = "refresh-token-to-revoke";
        const string tokenHash = "refresh-token-hash";
        var user = CreateUser();
        user.StartSession(tokenHash, Now.AddDays(1), Now.AddHours(-1));

        _tokenDigest.Setup(digest => digest.Hash(refreshToken)).Returns(tokenHash);
        _userRepository.Setup(repository => repository.GetBySessionTokenHashAsync(tokenHash)).ReturnsAsync(user);

        await _service.RevokeSessionAsync(refreshToken);

        user.SessionTokenHash.Should().BeNull();
        user.SessionExpiresAt.Should().BeNull();
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RegisterAsync_ShouldCreateUser_WhenEmailIsUnique()
    {
        var request = new UserRegisterRequest
        {
            Name = "John Doe",
            Email = "john.doe@example.com",
            Password = "Password123!"
        };

        _userRepository
            .Setup(repository => repository.GetByEmailAsync(It.Is<EmailAddress>(email => email.Value == request.Email)))
            .ReturnsAsync((User?)null);
        _passwordHasher.Setup(hasher => hasher.HashPassword(request.Password)).Returns("hashed-password");

        var result = await _service.RegisterAsync(request);

        result.Name.Should().Be(request.Name);
        result.Email.Should().Be(request.Email);
        result.IsActive.Should().BeTrue();
        _userRepository.Verify(repository => repository.AddAsync(It.Is<User>(user =>
            user.Email.Value == request.Email
            && user.Name == request.Name
            && user.PasswordHash == "hashed-password")), Times.Once);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RegisterAsync_ShouldThrowConflictException_WhenEmailAlreadyExists()
    {
        var request = new UserRegisterRequest
        {
            Name = "John Doe",
            Email = "john.doe@example.com",
            Password = "Password123!"
        };

        _userRepository
            .Setup(repository => repository.GetByEmailAsync(It.Is<EmailAddress>(email => email.Value == request.Email)))
            .ReturnsAsync(CreateUser(email: request.Email));

        Func<Task> act = () => _service.RegisterAsync(request);

        await act.Should().ThrowAsync<ConflictException>()
            .WithMessage("E-mail já cadastrado no sistema.");
        _userRepository.Verify(repository => repository.AddAsync(It.IsAny<User>()), Times.Never);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task LoginAsync_ShouldReturnTokens_WhenCredentialsAreValid()
    {
        var request = new UserLoginRequest
        {
            Email = "john.doe@example.com",
            Password = "Password123!"
        };
        var user = CreateUser(email: request.Email, passwordHash: "hashed-password");

        _userRepository
            .Setup(repository => repository.GetByEmailAsync(It.Is<EmailAddress>(email => email.Value == request.Email)))
            .ReturnsAsync(user);
        _passwordHasher
            .Setup(hasher => hasher.VerifyPassword(request.Password, user.PasswordHash))
            .Returns(true);
        _refreshTokenGenerator.Setup(generator => generator.Generate()).Returns("refresh-token");
        _tokenDigest.Setup(digest => digest.Hash("refresh-token")).Returns("refresh-token-hash");
        _accessTokenIssuer
            .Setup(issuer => issuer.Issue(user, Now))
            .Returns(new IssuedAccessToken("access-token", Now.AddMinutes(15)));

        var result = await _service.LoginAsync(request);

        result.AccessToken.Should().Be("access-token");
        result.RefreshToken.Should().Be("refresh-token");
        user.SessionTokenHash.Should().Be("refresh-token-hash");
        user.SessionTokenHash.Should().NotBe(result.RefreshToken);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task LoginAsync_ShouldThrowUnauthorizedException_WhenUserDoesNotExist()
    {
        var request = new UserLoginRequest
        {
            Email = "nonexistent@example.com",
            Password = "Password123!"
        };

        _userRepository
            .Setup(repository => repository.GetByEmailAsync(It.IsAny<EmailAddress>()))
            .ReturnsAsync((User?)null);

        Func<Task> act = () => _service.LoginAsync(request);

        await act.Should().ThrowAsync<UnauthorizedException>()
            .WithMessage("E-mail ou senha inválidos.");
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task LoginAsync_ShouldThrowUnauthorizedException_WhenPasswordIsIncorrect()
    {
        var request = new UserLoginRequest
        {
            Email = "john.doe@example.com",
            Password = "WrongPassword"
        };
        var user = CreateUser(email: request.Email, passwordHash: "hashed-password");

        _userRepository
            .Setup(repository => repository.GetByEmailAsync(It.IsAny<EmailAddress>()))
            .ReturnsAsync(user);
        _passwordHasher
            .Setup(hasher => hasher.VerifyPassword(request.Password, user.PasswordHash))
            .Returns(false);

        Func<Task> act = () => _service.LoginAsync(request);

        await act.Should().ThrowAsync<UnauthorizedException>()
            .WithMessage("E-mail ou senha inválidos.");
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteAccountAsync_ShouldRemoveReviewsThroughMovieAggregateBeforeDeletingUser()
    {
        var userId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var user = CreateUser(userId);
        var movie = CreateMovie();
        var reviewToRemove = movie.AddReview(
            Guid.NewGuid(),
            userId,
            ReviewScore.From(4),
            "Review to remove",
            Now.AddDays(-2));
        var remainingReview = movie.AddReview(
            Guid.NewGuid(),
            otherUserId,
            ReviewScore.From(2),
            "Review to keep",
            Now.AddDays(-1));
        var userRemovedAfterAggregateUpdate = false;

        _userRepository.Setup(repository => repository.GetByIdAsync(userId)).ReturnsAsync(user);
        _reviewRepository
            .Setup(repository => repository.GetByUserIdAsync(userId))
            .ReturnsAsync((IReadOnlyList<Review>)new[] { reviewToRemove });
        _movieRepository
            .Setup(repository => repository.ForReviewAsync(movie.Id, userId, reviewToRemove.Id))
            .ReturnsAsync(movie);
        _userRepository
            .Setup(repository => repository.Remove(user))
            .Callback(() =>
            {
                movie.Reviews.Should().ContainSingle().Which.Should().BeSameAs(remainingReview);
                userRemovedAfterAggregateUpdate = true;
            });
        _unitOfWork
            .Setup(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Callback(() => userRemovedAfterAggregateUpdate.Should().BeTrue())
            .ReturnsAsync(1);

        await _service.DeleteAccountAsync(userId);

        movie.Reviews.Should().ContainSingle().Which.Should().BeSameAs(remainingReview);
        movie.ReviewsCount.Should().Be(1);
        movie.AverageRating.Should().Be(2);
        movie.UpdatedAt.Should().Be(Now);
        _reviewRepository.Verify(repository => repository.GetByUserIdAsync(userId), Times.Once);
        _movieRepository.Verify(repository => repository.ForReviewAsync(movie.Id, userId, reviewToRemove.Id), Times.Once);
        _userRepository.Verify(repository => repository.Remove(user), Times.Once);
        _unitOfWork.Verify(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    private static User CreateUser(
        Guid? id = null,
        string email = "john.doe@example.com",
        string passwordHash = "hashed-password")
    {
        return User.Register(
            id ?? Guid.NewGuid(),
            "John Doe",
            EmailAddress.Create(email),
            passwordHash,
            Now.AddDays(-30));
    }

    private static Movie CreateMovie()
    {
        var metadata = MovieMetadata.ForManual(
            "Test Movie",
            "Test description",
            "Test synopsis",
            "Test Director",
            "Test Cast",
            2026,
            120,
            "12",
            "https://images.example.com/poster.jpg",
            backdropUrl: null,
            "https://videos.example.com/trailer",
            2026);

        return Movie.CreateManual(
            Guid.NewGuid(),
            metadata,
            new[] { Genre.Create(Guid.NewGuid(), "Drama") },
            StreamingCatalog.Empty,
            Now.AddDays(-3));
    }
}
