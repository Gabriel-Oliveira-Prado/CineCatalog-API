namespace CineCatalog_API.Application.Ports;

/// <summary>Confirma as alterações preparadas pelos repositórios na mesma unidade de trabalho.</summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
