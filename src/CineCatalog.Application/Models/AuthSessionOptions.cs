namespace CineCatalog_API.Application.Models;

/// <summary>Prazo de renovação da sessão definido pela configuração da API.</summary>
public sealed class AuthSessionOptions
{
    public double RefreshTokenDurationDays { get; init; } = 30;
}
