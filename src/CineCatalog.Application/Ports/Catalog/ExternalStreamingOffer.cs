namespace CineCatalog_API.Application.Ports;

/// <summary>Dados de uma oferta externa, sem dependência do formato JSON do fornecedor.</summary>
public sealed record ExternalStreamingOffer(
    int ProviderId,
    string Name,
    string Availability,
    string? Link,
    string? LogoPath);
