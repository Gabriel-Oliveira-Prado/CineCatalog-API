namespace CineCatalog_API.Application.Ports;

/// <summary>Estado de uma dependência monitorada para o painel.</summary>
public record ServiceHealth(string Name,string Status,long Milliseconds);
