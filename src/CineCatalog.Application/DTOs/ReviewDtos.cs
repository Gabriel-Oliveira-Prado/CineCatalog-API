using System;

namespace CineCatalog_API.Application.DTOs
{
    public sealed record ReviewActivity(Guid MovieId, string MovieTitle, int Rating, string Comment, DateTime ActivityAt, bool HasSpoiler);

    public class ReviewCreateRequest
    {
        public bool HasSpoiler { get; set; }
        public int Rating { get; set; } // 1 to 5
        public string Comment { get; set; } = string.Empty;
    }

    public class ReviewUpdateRequest
    {
        public bool? HasSpoiler { get; set; }
        public int Rating { get; set; } // 1 to 5
        public string Comment { get; set; } = string.Empty;
    }

    public class ReviewResponse
    {
        public bool HasSpoiler { get; set; }
        public Guid Id { get; set; }
        public Guid MovieId { get; set; }
        public Guid UserId { get; set; }
        public string UserName { get; set; } = string.Empty;
        public string? UserAvatarUrl { get; set; }
        public int Rating { get; set; }
        public string Comment { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
