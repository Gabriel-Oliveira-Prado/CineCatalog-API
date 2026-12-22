namespace CineCatalog_API.Application.Ports;

/// <summary>Lote de eventos privados e cursor para continuar na mesma categoria.</summary>
public record HistoryPage(IReadOnlyList<HistoryItem> Items, string? NextCursor);
