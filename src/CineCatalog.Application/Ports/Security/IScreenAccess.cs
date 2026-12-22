namespace CineCatalog_API.Application.Ports;

/// <summary>Resolve a visibilidade da navegação e a permissão de acesso por conta.</summary>
public interface IScreenAccess
{
    Task<CineCatalog_API.Domain.Entities.AccountLevel> LevelAsync(Guid id, CancellationToken ct);
    Task<List<ScreenAccess>> ForSessionAsync(Guid? userId, CancellationToken ct);
    Task<bool> AllowsAsync(Guid userId, string key, CancellationToken ct);
}
