namespace CineCatalog_API.Application.Ports;

/// <summary>Resultados limitados de respostas ou interações; cursor nulo indica a última página.</summary>
public record ThreadPage<T>(IReadOnlyList<T> Items, string? NextCursor);
