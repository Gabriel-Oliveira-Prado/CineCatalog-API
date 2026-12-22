using CineCatalog_API.Application.DTOs;

namespace CineCatalog_API.Application.Ports;

public interface IPopularCatalog
{
    Task<List<MovieResponse>> ReadAsync(CancellationToken ct);
    Task PublishAsync(IReadOnlyList<Guid> ids, DateTime updatedAt, CancellationToken ct);
}
