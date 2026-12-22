namespace CineCatalog_API.Application.DTOs;

/// <summary>Resultado interno da autenticação. O controlador grava os tokens em cookies HttpOnly e devolve apenas as datas de expiração.</summary>
public class TokenResponse
{
    public string AccessToken { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty;
    public DateTime AccessTokenExpiresAt { get; set; }
    public DateTime RefreshTokenExpiresAt { get; set; }
}
