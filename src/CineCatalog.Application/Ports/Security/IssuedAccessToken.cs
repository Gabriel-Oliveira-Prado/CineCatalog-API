namespace CineCatalog_API.Application.Ports;

/// <summary>Valor e vencimento de um token recém-emitido. Não é uma resposta HTTP.</summary>
public sealed record IssuedAccessToken(string Value, DateTime ExpiresAt);
