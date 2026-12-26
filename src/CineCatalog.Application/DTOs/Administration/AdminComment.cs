namespace CineCatalog_API.Application.DTOs.Administration;

/// <summary>Comentário de uma conta selecionada. TargetId identifica o filme; ReviewId é usado na remoção.</summary>
public sealed record AdminComment(
    Guid Id,
    string Title,
    string Text,
    DateTime Date,
    string Image,
    string? Label,
    Guid TargetId)
{
    public Guid ReviewId => Id;
    public bool Active => true;
}
