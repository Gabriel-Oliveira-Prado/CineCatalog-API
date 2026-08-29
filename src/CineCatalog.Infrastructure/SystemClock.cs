using CineCatalog_API.Application.Ports;

namespace CineCatalog_API.Infrastructure;

public sealed class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}
