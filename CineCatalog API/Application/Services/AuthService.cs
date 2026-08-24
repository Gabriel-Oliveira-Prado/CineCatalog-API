using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Interfaces;
using CineCatalog_API.Application.Mappings;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Domain.Interfaces;
using Microsoft.Extensions.Configuration;

namespace CineCatalog_API.Application.Services
{
    public class AuthService : IAuthService
    {
        private readonly IUserRepository _userRepository;
        private readonly IPasswordHasher _passwordHasher;
        private readonly ITokenService _tokenService;
        private readonly double _refreshTokenDurationDays;

        public AuthService(
            IUserRepository userRepository,
            IPasswordHasher passwordHasher,
            ITokenService tokenService,
            IConfiguration configuration)
        {
            _userRepository = userRepository;
            _passwordHasher = passwordHasher;
            _tokenService = tokenService;

            var configuredDuration = configuration["Jwt:RefreshTokenDurationInDays"] ?? "7";
            if (!double.TryParse(configuredDuration, NumberStyles.Float, CultureInfo.InvariantCulture, out _refreshTokenDurationDays)
                || _refreshTokenDurationDays <= 0)
            {
                throw new InvalidOperationException("Jwt:RefreshTokenDurationInDays must be a positive number.");
            }
        }

        public async Task<UserResponse> RegisterAsync(UserRegisterRequest request)
        {
            var existingUser = await _userRepository.GetByEmailAsync(request.Email);
            if (existingUser != null)
            {
                throw new ConflictException("E-mail já cadastrado no sistema.");
            }

            var user = new User
            {
                Id = Guid.NewGuid(),
                Name = request.Name,
                Email = request.Email,
                PasswordHash = _passwordHasher.HashPassword(request.Password),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
                IsActive = true
            };

            await _userRepository.AddAsync(user);
            return EntityMapper.ToResponse(user);
        }

        public async Task<TokenResponse> LoginAsync(UserLoginRequest request)
        {
            var user = await _userRepository.GetByEmailAsync(request.Email);
            if (user == null || !_passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
            {
                throw new UnauthorizedException("E-mail ou senha inválidos.");
            }

            if (!user.IsActive)
            {
                throw new UnauthorizedException("Esta conta está desativada.");
            }

            var refreshToken = _tokenService.GenerateRefreshToken();
            var refreshTokenExpiresAt = DateTime.UtcNow.AddDays(_refreshTokenDurationDays);

            // Only a one-way digest is persisted. A database leak must not expose live sessions.
            user.RefreshToken = HashRefreshToken(refreshToken);
            user.RefreshTokenExpiry = refreshTokenExpiresAt;
            user.UpdatedAt = DateTime.UtcNow;
            await _userRepository.UpdateAsync(user);

            var accessToken = _tokenService.GenerateAccessToken(user);
            return CreateTokenResponse(accessToken, refreshToken, refreshTokenExpiresAt);
        }

        public async Task<TokenResponse> RefreshTokenAsync(string refreshToken)
        {
            if (string.IsNullOrWhiteSpace(refreshToken))
            {
                throw new UnauthorizedException("Sessão inválida ou expirada.");
            }

            var user = await _userRepository.GetByRefreshTokenHashAsync(HashRefreshToken(refreshToken));
            if (user == null || !user.IsActive || user.RefreshTokenExpiry <= DateTime.UtcNow)
            {
                throw new UnauthorizedException("Sessão inválida ou expirada.");
            }

            var newRefreshToken = _tokenService.GenerateRefreshToken();
            var refreshTokenExpiresAt = DateTime.UtcNow.AddDays(_refreshTokenDurationDays);

            // Rotation makes a captured refresh token single-use.
            user.RefreshToken = HashRefreshToken(newRefreshToken);
            user.RefreshTokenExpiry = refreshTokenExpiresAt;
            user.UpdatedAt = DateTime.UtcNow;
            await _userRepository.UpdateAsync(user);

            var newAccessToken = _tokenService.GenerateAccessToken(user);
            return CreateTokenResponse(newAccessToken, newRefreshToken, refreshTokenExpiresAt);
        }

        public async Task RevokeSessionAsync(string? refreshToken)
        {
            if (string.IsNullOrWhiteSpace(refreshToken))
            {
                return;
            }

            var user = await _userRepository.GetByRefreshTokenHashAsync(HashRefreshToken(refreshToken));
            if (user == null)
            {
                return;
            }

            user.RefreshToken = null;
            user.RefreshTokenExpiry = null;
            user.UpdatedAt = DateTime.UtcNow;
            await _userRepository.UpdateAsync(user);
        }

        public async Task<UserResponse> GetProfileAsync(Guid userId)
        {
            var user = await _userRepository.GetByIdAsync(userId);
            if (user == null)
            {
                throw new NotFoundException("Usuário não encontrado.");
            }

            return EntityMapper.ToResponse(user);
        }

        public async Task<UserResponse> UpdateProfileAsync(Guid userId, UserUpdateProfileRequest request)
        {
            var user = await _userRepository.GetByIdAsync(userId);
            if (user == null)
            {
                throw new NotFoundException("Usuário não encontrado.");
            }

            if (!string.Equals(user.Email, request.Email, StringComparison.OrdinalIgnoreCase))
            {
                var existingUser = await _userRepository.GetByEmailAsync(request.Email);
                if (existingUser != null)
                {
                    throw new ConflictException("Este e-mail já está em uso por outro usuário.");
                }
            }

            user.Name = request.Name;
            user.Email = request.Email;
            user.AvatarUrl = request.AvatarUrl;
            user.UpdatedAt = DateTime.UtcNow;
            await _userRepository.UpdateAsync(user);

            return EntityMapper.ToResponse(user);
        }

        public async Task ChangePasswordAsync(Guid userId, ChangePasswordRequest request)
        {
            var user = await _userRepository.GetByIdAsync(userId);
            if (user == null)
            {
                throw new NotFoundException("Usuário não encontrado.");
            }

            if (!_passwordHasher.VerifyPassword(request.CurrentPassword, user.PasswordHash))
            {
                throw new BadRequestException("A senha atual está incorreta.");
            }

            if (request.CurrentPassword == request.NewPassword)
            {
                throw new BadRequestException("A nova senha não pode ser igual à senha atual.");
            }

            user.PasswordHash = _passwordHasher.HashPassword(request.NewPassword);
            user.RefreshToken = null;
            user.RefreshTokenExpiry = null;
            user.UpdatedAt = DateTime.UtcNow;
            await _userRepository.UpdateAsync(user);
        }

        public async Task DeleteAccountAsync(Guid userId)
        {
            var user = await _userRepository.GetByIdAsync(userId);
            if (user == null)
            {
                throw new NotFoundException("Usuário não encontrado.");
            }

            await _userRepository.DeleteAsync(user);
        }

        private TokenResponse CreateTokenResponse(string accessToken, string refreshToken, DateTime refreshTokenExpiresAt)
        {
            return new TokenResponse
            {
                AccessToken = accessToken,
                RefreshToken = refreshToken,
                AccessTokenExpiresAt = _tokenService.GetAccessTokenExpirationUtc(),
                RefreshTokenExpiresAt = refreshTokenExpiresAt
            };
        }

        private static string HashRefreshToken(string refreshToken)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken));
            return Convert.ToBase64String(bytes);
        }
    }
}
