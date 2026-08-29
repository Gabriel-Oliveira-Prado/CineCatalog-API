using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using Microsoft.IdentityModel.Tokens;

namespace CineCatalog_API.Infrastructure.Security;

public sealed class TokenService : IAccessTokenIssuer, IRefreshTokenGenerator
{
    private readonly JwtTokenOptions _options;

    public TokenService(JwtTokenOptions options)
    {
        _options = options;
    }

    public IssuedAccessToken Issue(User user, DateTime now)
    {
        var tokenHandler = new JwtSecurityTokenHandler();
        var expiresAt = now.AddMinutes(_options.AccessTokenDurationMinutes);
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Name),
            new Claim(ClaimTypes.Email, user.Email.Value),
            new Claim(
                AuthClaimNames.SessionHash,
                user.SessionTokenHash
                    ?? throw new InvalidOperationException("Cannot issue an access token without an active session."))
        };
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = expiresAt,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.Key)),
                SecurityAlgorithms.HmacSha256Signature),
            Issuer = _options.Issuer,
            Audience = _options.Audience
        };

        return new IssuedAccessToken(tokenHandler.WriteToken(tokenHandler.CreateToken(descriptor)), expiresAt);
    }

    public string Generate()
    {
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
    }
}
