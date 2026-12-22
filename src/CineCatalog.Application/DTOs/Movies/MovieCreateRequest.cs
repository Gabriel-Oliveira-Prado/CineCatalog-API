namespace CineCatalog_API.Application.DTOs;

/// <summary>Metadados e identificadores de gêneros enviados para cadastrar um filme.</summary>
public class MovieCreateRequest
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Synopsis { get; set; } = string.Empty;
    public string Director { get; set; } = string.Empty;
    public string Cast { get; set; } = string.Empty;
    public int ReleaseYear { get; set; }
    public int DurationMinutes { get; set; }
    public string Rating { get; set; } = string.Empty;
    public string ImageUrl { get; set; } = string.Empty;
    public string TrailerUrl { get; set; } = string.Empty;
    public string StreamingPlatforms { get; set; } = string.Empty;
    public List<Guid> GenreIds { get; set; } = new List<Guid>();
}
