namespace CineCatalog_API.Application.Ports;

public interface ICatalogIndex
{
    Task<Guid[]> SearchAsync(string query, CancellationToken ct);
    Task RefreshAsync(CancellationToken ct);
}
