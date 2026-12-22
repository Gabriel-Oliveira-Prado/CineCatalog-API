namespace CineCatalog_API.Application.Ports;

/// <summary>Nome artístico, personagem e caminho da foto no elenco.</summary>
public record CastCredit(string Name,string? Character,string? PhotoUrl);
