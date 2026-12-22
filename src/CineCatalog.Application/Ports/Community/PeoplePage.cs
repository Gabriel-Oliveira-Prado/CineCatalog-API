namespace CineCatalog_API.Application.Ports;

/// <summary>Pessoas encontradas e identificador para buscar a próxima página.</summary>
public record PeoplePage(List<Connection> Items, Guid? NextCursor);
