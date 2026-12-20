namespace CineCatalog_API.Application.Ports;

public record ServiceHealth(string Name,string Status,long Milliseconds);
public interface IServiceMonitor
{
    Task<ServiceHealth[]> CheckAsync(CancellationToken ct);
}
