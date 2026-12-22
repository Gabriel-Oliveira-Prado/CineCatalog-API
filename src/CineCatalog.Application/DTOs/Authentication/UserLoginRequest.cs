namespace CineCatalog_API.Application.DTOs;

/// <summary>Credenciais usadas apenas para iniciar uma sessão.</summary>
public class UserLoginRequest
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}
