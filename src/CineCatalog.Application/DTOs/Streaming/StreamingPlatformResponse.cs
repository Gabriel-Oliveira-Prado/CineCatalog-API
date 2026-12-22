namespace CineCatalog_API.Application.DTOs;

/// <summary>Oferta de um provedor em uma modalidade, como assinatura ou aluguel.</summary>
public class StreamingPlatformResponse
{
    public int ProviderId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Availability { get; set; } = string.Empty;
    public string? Link { get; set; }
    public string? LogoPath { get; set; }
}
