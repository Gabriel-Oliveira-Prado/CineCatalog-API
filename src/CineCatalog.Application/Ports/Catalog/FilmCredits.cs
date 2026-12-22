namespace CineCatalog_API.Application.Ports;

/// <summary>Elenco e todos os diretores obtidos da mesma consulta de créditos.</summary>
public record FilmCredits(IReadOnlyList<CastCredit> Cast, IReadOnlyList<string> Directors);
