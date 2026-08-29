using CineCatalog_API.Domain.Entities;

namespace CineCatalog_API.Application.Ports;

public interface IPasswordHasher
{
    string HashPassword(string password);
    bool VerifyPassword(string password, string hashedPassword);
}

public sealed record IssuedAccessToken(string Value, DateTime ExpiresAt);

public interface IAccessTokenIssuer
{
    IssuedAccessToken Issue(User user, DateTime now);
}

public interface IRefreshTokenGenerator
{
    string Generate();
}

public interface ITokenDigest
{
    string Hash(string token);
}
