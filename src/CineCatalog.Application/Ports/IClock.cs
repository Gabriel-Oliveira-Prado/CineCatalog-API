namespace CineCatalog_API.Application.Ports;

public interface IClock
{
    DateTime UtcNow { get; }
}
