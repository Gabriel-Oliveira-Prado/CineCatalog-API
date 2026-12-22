namespace CineCatalog_API.Application.Ports;

/// <summary>Totais do perfil respeitando a visibilidade dos favoritos.</summary>
public record ProfileStats(int Rated, double Average, long Minutes, int KnownDurations, string[] Genres,
    int DistinctMovies, bool IncludesFavorites);
