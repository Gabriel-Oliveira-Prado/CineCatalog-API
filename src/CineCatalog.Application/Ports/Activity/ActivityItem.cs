namespace CineCatalog_API.Application.Ports;

/// <summary>Resumo de uma ação no histórico privado.</summary>
public record ActivityItem(Guid Id, Guid MovieId, string MovieTitle, string Kind, DateTime ActivityAt);
