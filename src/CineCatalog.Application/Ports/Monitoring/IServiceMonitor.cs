namespace CineCatalog_API.Application.Ports;

/// <summary>Consulta a saúde dos serviços sem vincular a aplicação aos respectivos clientes.</summary>
public interface IServiceMonitor
{
    Task<ServiceHealth[]> CheckAsync(CancellationToken ct);
}
