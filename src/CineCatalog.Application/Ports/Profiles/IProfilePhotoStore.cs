namespace CineCatalog_API.Application.Ports;

// A foto é carregada separadamente: consultas ao catálogo e às avaliações não transportam os pixels.
public interface IProfilePhotoStore
{
    Task SetAsync(Guid userId, Guid version, byte[] png, CancellationToken ct);
    Task RemoveAsync(Guid userId, CancellationToken ct);
    Task<byte[]?> ReadAsync(Guid userId, Guid version, CancellationToken ct);
}
