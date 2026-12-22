namespace CineCatalog_API.Application.Ports;

/// <summary>Resumo de uma playlist pública sem carregar seus filmes.</summary>
public record ProfileList(Guid Id, string Name, int Count);
