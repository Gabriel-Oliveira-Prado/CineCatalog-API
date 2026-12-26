namespace CineCatalog_API.Application.DTOs;

/// <summary>Dados públicos do perfil. A foto é mantida se não houver novos pixels nem pedido de remoção.</summary>
public sealed record EditAppearance(string? Bio, byte[]? PhotoRgb = null, bool RemovePhoto = false);
