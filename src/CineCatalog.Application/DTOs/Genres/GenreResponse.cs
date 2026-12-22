namespace CineCatalog_API.Application.DTOs;

/// <summary>Identificador e nome do gênero exibidos no catálogo.</summary>
public class GenreResponse
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
}
