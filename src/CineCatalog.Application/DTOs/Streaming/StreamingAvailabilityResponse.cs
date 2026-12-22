namespace CineCatalog_API.Application.DTOs;

/// <summary>Disponibilidade regional, fonte e link de consulta das ofertas de um filme.</summary>
public class StreamingAvailabilityResponse
{
    public string Region { get; set; } = "BR";
    public string Source { get; set; } = "JustWatch via TMDB";
    public string? Link { get; set; }
    public List<StreamingPlatformResponse> Platforms { get; set; } = new();
}
