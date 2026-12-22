namespace CineCatalog_API.Application.DTOs;

/// <summary>Confirma a senha atual antes de substituir a credencial e encerrar a sessão.</summary>
public class ChangePasswordRequest
{
    public string CurrentPassword { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
}
