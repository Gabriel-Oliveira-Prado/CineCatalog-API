namespace CineCatalog_API.Application.Ports;

/// <summary>Termo pesquisado e instante da busca privada.</summary>
public record RecentSearch(string Term, DateTime At);
