namespace CineCatalog_API.Application.Ports;

/// <summary>Prévia limitada dos filmes de uma nota, acompanhada do total real daquela faixa.</summary>
public record ProfileTier(int Rating, int TotalCount, IReadOnlyList<ProfileReview> Items);
