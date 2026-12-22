namespace CineCatalog_API.Application.Ports;

/// <summary>Grava ou lê a capa por usuário e versão, sem incluir a imagem nas consultas do perfil.</summary>
public interface IProfileCoverStore
{
    Task<Guid?> WriteAsync(Guid userId,byte[]? png,CancellationToken ct);
    Task<byte[]?> ReadAsync(Guid userId,Guid version,CancellationToken ct);
}
