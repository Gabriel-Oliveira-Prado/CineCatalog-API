using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Interfaces;
using CineCatalog_API.Application.Mappings;
using CineCatalog_API.Application.Models;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Domain.ValueObjects;

namespace CineCatalog_API.Application.Services;

public sealed class AuthService : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly IMovieRepository _movieRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IAccessTokenIssuer _accessTokenIssuer;
    private readonly IRefreshTokenGenerator _refreshTokenGenerator;
    private readonly ITokenDigest _tokenDigest;
    private readonly IClock _clock;
    private readonly IUnitOfWork _unitOfWork;
    private readonly AuthSessionOptions _options;

    public AuthService(
        IUserRepository userRepository,
        IMovieRepository movieRepository,
        IPasswordHasher passwordHasher,
        IAccessTokenIssuer accessTokenIssuer,
        IRefreshTokenGenerator refreshTokenGenerator,
        ITokenDigest tokenDigest,
        IClock clock,
        IUnitOfWork unitOfWork,
        AuthSessionOptions options)
    {
        if (options.RefreshTokenDurationDays <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "RefreshTokenDurationDays must be positive.");
        }

        _userRepository = userRepository;
        _movieRepository = movieRepository;
        _passwordHasher = passwordHasher;
        _accessTokenIssuer = accessTokenIssuer;
        _refreshTokenGenerator = refreshTokenGenerator;
        _tokenDigest = tokenDigest;
        _clock = clock;
        _unitOfWork = unitOfWork;
        _options = options;
    }

    public async Task<UserResponse> RegisterAsync(UserRegisterRequest request)
    {
        var email = EmailAddress.Create(request.Email);
        if (await _userRepository.GetByEmailAsync(email) is not null)
        {
            throw new ConflictException("E-mail já cadastrado no sistema.");
        }

        if (await _userRepository.IsNameTakenAsync(request.Name, null))
            throw new ConflictException("Este nome de usuário já está em uso.");
        var user = User.Register(
            Guid.NewGuid(),
            request.Name,
            email,
            _passwordHasher.HashPassword(request.Password),
            _clock.UtcNow);

        await _userRepository.AddAsync(user);
        await _unitOfWork.SaveChangesAsync();
        return EntityMapper.ToResponse(user);
    }

    public async Task<TokenResponse> LoginAsync(UserLoginRequest request)
    {
        var email = EmailAddress.Create(request.Email);
        var user = await _userRepository.GetByEmailAsync(email);
        if (user is null || !_passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
        {
            throw new UnauthorizedException("E-mail ou senha inválidos.");
        }

        if (!user.IsActive)
        {
            throw new UnauthorizedException("Esta conta está desativada.");
        }

        return await StartNewSessionAsync(user);
    }

    public async Task<TokenResponse> RefreshTokenAsync(string refreshToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            throw new UnauthorizedException("Sessão inválida ou expirada.");
        }

        var tokenHash = _tokenDigest.Hash(refreshToken);
        var user = await _userRepository.GetBySessionTokenHashAsync(tokenHash);
        if (user is null || !user.HasActiveSession(tokenHash, _clock.UtcNow))
        {
            throw new UnauthorizedException("Sessão inválida ou expirada.");
        }

        return await StartNewSessionAsync(user);
    }

    public async Task RevokeSessionAsync(string? refreshToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return;
        }

        var user = await _userRepository.GetBySessionTokenHashAsync(_tokenDigest.Hash(refreshToken));
        if (user is null)
        {
            return;
        }

        user.RevokeSession(_clock.UtcNow);
        await _unitOfWork.SaveChangesAsync();
    }

    public async Task<UserResponse> GetProfileAsync(Guid userId)
    {
        var user = await GetRequiredUserAsync(userId);
        return EntityMapper.ToResponse(user);
    }

    public async Task<UserResponse> UpdateProfileAsync(Guid userId, UserUpdateProfileRequest request)
    {
        var user = await GetRequiredUserAsync(userId);
        var email = EmailAddress.Create(request.Email);

        if (user.Email != email)
        {
            var existingUser = await _userRepository.GetByEmailAsync(email);
            if (existingUser is not null && existingUser.Id != userId)
            {
                throw new ConflictException("Este e-mail já está em uso por outro usuário.");
            }
        }

        if (await _userRepository.IsNameTakenAsync(request.Name, userId))
            throw new ConflictException("Este nome de usuário já está em uso.");
        user.UpdateProfile(request.Name, email, request.AvatarUrl ?? user.AvatarUrl, _clock.UtcNow, request.ShareFavorites);
        await _unitOfWork.SaveChangesAsync();
        return EntityMapper.ToResponse(user);
    }

    public async Task ChangePasswordAsync(Guid userId, ChangePasswordRequest request)
    {
        var user = await GetRequiredUserAsync(userId);
        if (!_passwordHasher.VerifyPassword(request.CurrentPassword, user.PasswordHash))
        {
            throw new BadRequestException("A senha atual está incorreta.");
        }

        if (request.CurrentPassword == request.NewPassword)
        {
            throw new BadRequestException("A nova senha não pode ser igual à senha atual.");
        }

        user.ChangePassword(_passwordHasher.HashPassword(request.NewPassword), _clock.UtcNow);
        await _unitOfWork.SaveChangesAsync();
    }

    public async Task DeleteAccountAsync(Guid userId)
    {
        var user = await GetRequiredUserAsync(userId);
        var now = _clock.UtcNow;
        Guid? afterMovieId = null;
        const int batchSize = 100;

        // O cursor avança pelo identificador imutável do filme. As alterações ficam
        // rastreadas até a confirmação única da exclusão da conta e das novas médias.
        while (true)
        {
            var movies = await _movieRepository.ReviewedByAsync(userId, afterMovieId, batchSize);
            foreach (var movie in movies)
            {
                // O rastreador pode já conhecer avaliações de terceiros. Só a do titular sai.
                var review = movie.Reviews.Single(r => r.UserId == userId);
                movie.RemoveReview(review.Id, userId, now);
            }

            if (movies.Count < batchSize) break;
            afterMovieId = movies[^1].Id;
        }

        _userRepository.Remove(user);
        await _unitOfWork.SaveChangesAsync();
    }

    private async Task<TokenResponse> StartNewSessionAsync(User user)
    {
        var now = _clock.UtcNow;
        var refreshToken = _refreshTokenGenerator.Generate();
        var refreshTokenExpiresAt = now.AddDays(_options.RefreshTokenDurationDays);

        user.StartSession(_tokenDigest.Hash(refreshToken), refreshTokenExpiresAt, now);
        var accessToken = _accessTokenIssuer.Issue(user, now);

        await _unitOfWork.SaveChangesAsync();
        return new TokenResponse
        {
            AccessToken = accessToken.Value,
            RefreshToken = refreshToken,
            AccessTokenExpiresAt = accessToken.ExpiresAt,
            RefreshTokenExpiresAt = refreshTokenExpiresAt
        };
    }

    private async Task<User> GetRequiredUserAsync(Guid userId)
    {
        return await _userRepository.GetByIdAsync(userId)
            ?? throw new NotFoundException("Usuário não encontrado.");
    }
}
