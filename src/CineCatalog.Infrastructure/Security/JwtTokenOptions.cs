namespace CineCatalog_API.Infrastructure.Security;

/// <summary>
/// Immutable JWT configuration shared by token issuance and validation.
/// Capturing one snapshot prevents the two sides from observing different reload states.
/// </summary>
public sealed class JwtTokenOptions
{
    public required string Key { get; init; }
    public required string Issuer { get; init; }
    public required string Audience { get; init; }
    public required double AccessTokenDurationMinutes { get; init; }
}
