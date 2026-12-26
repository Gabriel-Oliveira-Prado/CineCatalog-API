namespace CineCatalog_API.Application.DTOs;

/// <summary>Filmes relacionados à ficha aberta. Não depende da identidade do visitante.</summary>
public sealed record SimilarMovies(IReadOnlyList<MoviePreview> Items);
