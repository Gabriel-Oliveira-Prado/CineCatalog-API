namespace CineCatalog_API.Application.Ports;

/// <summary>Ofertas disponíveis por região antes do mapeamento da resposta.</summary>
public sealed record ExternalStreamingAvailability(
    string Region,
    string? Link,
    IReadOnlyList<ExternalStreamingOffer> Offers);
