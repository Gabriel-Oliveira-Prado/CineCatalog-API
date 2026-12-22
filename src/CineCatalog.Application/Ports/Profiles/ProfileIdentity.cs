namespace CineCatalog_API.Application.Ports;

/// <summary>Identidade pública do perfil, sem e-mail nem credenciais.</summary>
public record ProfileIdentity(Guid Id, string Name, string? AvatarUrl, string? Bio = null, Guid? CoverVersion = null);
