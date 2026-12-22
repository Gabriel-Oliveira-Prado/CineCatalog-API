namespace CineCatalog_API.Application.Ports;

/// <summary>Armazena apenas os eventos de navegação aceitos pelo adaptador HTTP.</summary>
public interface IBehaviorSamples
{
    Task AppendAsync(BehaviorPoint point, CancellationToken ct);
}
