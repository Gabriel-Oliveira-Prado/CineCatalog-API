using System.Security.Cryptography;
using System.Text;
using CineCatalog_API.Application.Ports;

namespace CineCatalog_API.Infrastructure.Security;

public sealed class TokenDigest : ITokenDigest
{
    public string Hash(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        return Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }
}
