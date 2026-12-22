namespace CineCatalog_API.Application.DTOs;

/// <summary>Dados privados da conta autenticada. Para outros visitantes, use a identidade pública do perfil.</summary>
public class UserResponse
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? AvatarUrl { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public bool IsActive { get; set; }
    public bool ShareFavorites { get; set; }
}
