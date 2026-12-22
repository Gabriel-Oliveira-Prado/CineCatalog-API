namespace CineCatalog_API.Application.DTOs;

/// <summary>Dados enviados no cadastro. A senha segue para o serviço de autenticação, nunca para a resposta.</summary>
public class UserRegisterRequest
{
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}
