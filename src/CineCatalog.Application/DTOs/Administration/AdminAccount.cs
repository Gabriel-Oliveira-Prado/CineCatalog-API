namespace CineCatalog_API.Application.DTOs.Administration;

/// <summary>Identidade, estado e permissões que o painel pode exibir. Não inclui e-mail ou credenciais.</summary>
public sealed record AdminAccount(
    Guid Id,
    string Title,
    bool Active,
    DateTime Date,
    string? Image,
    string Label,
    bool Protected);