namespace CineCatalog_API.Application.Ports;

/// <summary>Coleção e referências dos filmes de uma franquia.</summary>
public record FilmSeries(string Name, IReadOnlyList<ExternalMovieReference> Parts);
