namespace CineCatalog_API.Application.DTOs;

/// <summary>Filmes da franquia, com o título em exibição identificado por Current.</summary>
public sealed record MovieCollection(string Name, IReadOnlyList<MoviePreview> Items);
