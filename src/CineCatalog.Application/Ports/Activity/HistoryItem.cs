namespace CineCatalog_API.Application.Ports;

/// <summary>Uma ocorrência no histórico. Nota e comentário só aparecem quando se aplicam à ação.</summary>
public sealed record HistoryItem
{
    public Guid Id { get; init; }
    public Guid MovieId { get; init; }
    public required string MovieTitle { get; init; }
    public required string Kind { get; init; }
    public DateTime ActivityAt { get; init; }
    public int? Rating { get; init; }
    public string? Comment { get; init; }
    public bool HasSpoiler { get; init; }
}
