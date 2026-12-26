namespace CineCatalog_API.Application.DTOs.Administration;

/// <summary>Página de uma única seção administrativa. HasMore dispensa contar a tabela inteira.</summary>
public sealed record AdminPage<T>(IReadOnlyList<T> Items, bool HasMore)
{
    public static AdminPage<T> Empty { get; } = new(Array.Empty<T>(), false);
}
