namespace CineCatalog_API.Application.DTOs;

/// <summary>Resumo exibido nos cartazes. A nota do visitante é independente da média pública.</summary>
public class MovieResponse
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Director { get; set; } = string.Empty;
    public int ReleaseYear { get; set; }
    public int DurationMinutes { get; set; }
    public string Rating { get; set; } = string.Empty;
    public double AverageRating { get; set; }
    public int ReviewsCount { get; set; }
    public string ImageUrl { get; set; } = string.Empty;
    public string? BackdropUrl { get; set; }
    public List<StreamingPlatformResponse> StreamingPlatforms { get; set; } = new List<StreamingPlatformResponse>();
    public int? CurrentUserReviewRating { get; set; }
    public MovieResponse WithRating(int rating)
    {
        var copy = (MovieResponse)MemberwiseClone();
        copy.CurrentUserReviewRating = rating;
        return copy;
    }
    public DateTime CreatedAt { get; set; }
    public List<GenreResponse> Genres { get; set; } = new List<GenreResponse>();
}
