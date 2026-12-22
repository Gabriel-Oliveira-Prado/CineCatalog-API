namespace CineCatalog_API.Application.Ports;

/// <summary>Identidade pública mínima para menções e autores do feed.</summary>
public record FollowedPerson(Guid Id, string Name, string? AvatarUrl);
