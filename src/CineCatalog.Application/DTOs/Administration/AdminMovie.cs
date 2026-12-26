namespace CineCatalog_API.Application.DTOs.Administration;

/// <summary>Resultado da pesquisa de filmes. Text é a sinopse editável; Label identifica a direção.</summary>
public sealed record AdminMovie(
    Guid Id,
    string Title,
    string Text,
    DateTime Date,
    string Image,
    string Label);
