namespace CineCatalog_API.Application.DTOs;

/// <summary>Ficha pública compartilhável em cache. A conversa e a nota do visitante são consultadas pela rota paginada de avaliações.</summary>
public class MovieDetailResponse
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Synopsis { get; set; } = string.Empty;
    public string Director { get; set; } = string.Empty;
    public string Cast { get; set; } = string.Empty;
    public int ReleaseYear { get; set; }
    public int DurationMinutes { get; set; }
    public string Rating { get; set; } = string.Empty;
    public double AverageRating { get; set; }
    public int ReviewsCount { get; set; }
    public string ImageUrl { get; set; } = string.Empty;
    public string? BackdropUrl { get; set; }
    public string TrailerUrl { get; set; } = string.Empty;
    public List<StreamingPlatformResponse> StreamingPlatforms { get; set; } = new List<StreamingPlatformResponse>();
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public List<GenreResponse> Genres { get; set; } = new List<GenreResponse>();
    /// <summary>Campo de compatibilidade. Use GET /api/films/{id}/reviews para ler os comentários.</summary>
    public IReadOnlyList<ReviewResponse> Reviews => Array.Empty<ReviewResponse>();
}
