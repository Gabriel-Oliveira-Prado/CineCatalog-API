namespace CineCatalog_API.Application.Ports;

/// <summary>Identidade pública e estado dos vínculos vistos pela conta autenticada.</summary>
public record Connection(Guid Id, string Name, string? AvatarUrl, bool Following, bool FollowsYou);
