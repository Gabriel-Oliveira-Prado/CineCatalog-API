using System;
using System.Collections.Generic;

namespace CineCatalog_API.Application.DTOs
{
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

    public class MovieUpdateRequest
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
        public List<ReviewResponse> Reviews { get; set; } = new List<ReviewResponse>();
    }

    public class MovieQueryParameters
    {
        private const int MinPageSize = 1;
        private const int MaxPageSize = 50;
        private int _pageNumber = 1;
        private int _pageSize = 10;

        [System.ComponentModel.DataAnnotations.MaxLength(200, ErrorMessage = "Pesquise com até 200 caracteres.")]
        public string? Search { get; set; }
        [System.ComponentModel.DataAnnotations.Range(1, int.MaxValue)]
        public int? ProviderId { get; set; }
        [System.ComponentModel.DataAnnotations.MaxLength(120)]
        public string? Genre { get; set; }
        [System.ComponentModel.DataAnnotations.MaxLength(150)]
        public string? Director { get; set; }
        public int? ReleaseYear { get; set; }
        public double? MinRating { get; set; }
        [System.ComponentModel.DataAnnotations.Range(1, 6)]
        public int? Grade { get; set; }
        public int? MinDuration { get; set; }

        public int PageNumber
        {
            get => _pageNumber;
            set => _pageNumber = Math.Max(1, value);
        }

        public int PageSize
        {
            get => _pageSize;
            set => _pageSize = Math.Clamp(value, MinPageSize, MaxPageSize);
        }

        [System.ComponentModel.DataAnnotations.MaxLength(32)]
        public string? SortBy { get; set; }
        public bool IsDescending { get; set; } = false;
    }
}
