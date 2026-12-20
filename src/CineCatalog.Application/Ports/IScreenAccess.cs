namespace CineCatalog_API.Application.Ports;

// A tela é um recurso de navegação; a propriedade dos dados continua validada pelos serviços.
public record ScreenAccess(string Key, string Path, string Title, bool Allowed, bool Visible);
public interface IScreenAccess
{
    Task<CineCatalog_API.Domain.Entities.AccountLevel> LevelAsync(Guid id, CancellationToken ct);
    Task<List<ScreenAccess>> ForSessionAsync(Guid? userId, CancellationToken ct);
    Task<bool> AllowsAsync(Guid userId, string key, CancellationToken ct);
}
