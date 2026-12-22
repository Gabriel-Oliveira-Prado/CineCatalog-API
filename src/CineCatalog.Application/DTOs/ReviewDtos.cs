using System;

namespace CineCatalog_API.Application.DTOs
{
    public sealed record ReviewActivity(Guid MovieId, string MovieTitle, int Rating, string Comment, DateTime ActivityAt, bool HasSpoiler);

    public class ReviewCreateRequest
    {
        public Guid? MentionId { get; set; }
        public bool HasSpoiler { get; set; }
        public int Rating { get; set; } // F=1, D=2, C=3, B=4, A=5, S=6
        public string Comment { get; set; } = string.Empty;
    }

    public class ReviewUpdateRequest
    {
        public Guid? MentionId { get; set; }
        public bool? HasSpoiler { get; set; }
        public int Rating { get; set; } // F=1, D=2, C=3, B=4, A=5, S=6
        public string Comment { get; set; } = string.Empty;
    }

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
}
