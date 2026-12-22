namespace CineCatalog_API.Application.DTOs;

/// <summary>Avaliação publicada, com identidade pública do autor, menção opcional e quantidade de respostas.</summary>
public class ReviewResponse
{
    public bool HasSpoiler { get; set; }
    public Guid Id { get; set; }
    public Guid MovieId { get; set; }
    public int ReplyCount { get; set; }
    public Ports.FollowedPerson? Mention { get; set; }
    public Guid UserId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string? UserAvatarUrl { get; set; }
    public int Rating { get; set; }
    public string Comment { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
