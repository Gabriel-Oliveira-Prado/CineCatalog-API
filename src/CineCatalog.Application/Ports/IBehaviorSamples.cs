namespace CineCatalog_API.Application.Ports;

// Sem texto, coordenadas exatas, URL, conta ou identificador persistente. Um lote corresponde a uma visita de página.
public record BehaviorPoint(Guid Visit, int Step, string Page, string Device, string Action, int X, int Y, int Seconds);
public interface IBehaviorSamples { Task AppendAsync(BehaviorPoint point,CancellationToken ct); }
