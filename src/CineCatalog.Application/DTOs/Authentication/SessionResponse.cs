namespace CineCatalog_API.Application.DTOs;

/// <summary>Datas de expiração enviadas ao navegador após login ou renovação. Não contém os tokens.</summary>
public class SessionResponse
{
    public DateTime AccessTokenExpiresAt { get; set; }
    public DateTime RefreshTokenExpiresAt { get; set; }
}
