using CineCatalog_API.Domain.Entities;

namespace CineCatalog_API.Application.Ports;

/// <summary>Consultas distintas para editar a própria playlist e consultar uma cópia pública.</summary>
public interface IPlaylistRepository
{
    Task<MovieList?> FindOwnedAsync(Guid owner, Guid id, CancellationToken ct);
    Task<MovieList?> FindPublishedAsync(Guid id, CancellationToken ct);
    Task<bool> HasNameAsync(Guid owner, Guid exceptId, string name, CancellationToken ct);
    void Add(MovieList playlist);
}
