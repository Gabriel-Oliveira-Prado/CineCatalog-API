namespace CineCatalog_API.Application.DTOs;

/// <summary>Atualização da própria conta. O identificador vem da sessão; a preferência ausente mantém o valor anterior.</summary>
public class UserUpdateProfileRequest
{
    public bool? ShareFavorites { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? AvatarUrl { get; set; }
}
