namespace CineCatalog_API.Application.DTOs;

/// <summary>Nome do gênero a cadastrar no catálogo.</summary>
public class GenreCreateRequest
{
    public string Name { get; set; } = string.Empty;
}
