using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Domain.Entities;

namespace CineCatalog_API.Application.Mappings;

public static class EntityMapper
{
    public static UserResponse ToResponse(User user)
    {
        return new UserResponse
        {
            Id = user.Id,
            Name = user.Name,
            Email = user.Email.Value,
            AvatarUrl = user.AvatarUrl,
            ShareFavorites = user.ShareFavorites,
            CreatedAt = user.CreatedAt,
            UpdatedAt = user.UpdatedAt,
            IsActive = user.IsActive
        };
    }

    public static GenreResponse ToResponse(Genre genre)
    {
        return new GenreResponse { Id = genre.Id, Name = genre.Name };
    }

    public static MovieResponse ToResponse(Movie movie)
    {
        return new MovieResponse
        {
            Id = movie.Id,
            Title = movie.Title,
            Description = movie.Description,
            Director = movie.Director,
            ReleaseYear = movie.ReleaseYear,
            DurationMinutes = movie.DurationMinutes,
            Rating = movie.Rating,
            AverageRating = movie.AverageRating,
            ReviewsCount = movie.ReviewsCount,
            ImageUrl = movie.ImageUrl,
            BackdropUrl = movie.BackdropUrl,
            StreamingPlatforms = StreamingPlatformsJson.ToResponse(movie.StreamingCatalog),
            CreatedAt = movie.CreatedAt,
            Genres = movie.Genres.Select(ToResponse).ToList()
        };
    }

    public static MovieDetailResponse ToDetailResponse(Movie movie)
    {
        return new MovieDetailResponse
        {
            Id = movie.Id,
            Title = movie.Title,
            Description = movie.Description,
            Synopsis = movie.Synopsis,
            Director = movie.Director,
            Cast = movie.Cast,
            ReleaseYear = movie.ReleaseYear,
            DurationMinutes = movie.DurationMinutes,
            Rating = movie.Rating,
            AverageRating = movie.AverageRating,
            ReviewsCount = movie.ReviewsCount,
            ImageUrl = movie.ImageUrl,
            BackdropUrl = movie.BackdropUrl,
            TrailerUrl = movie.TrailerUrl,
            StreamingPlatforms = StreamingPlatformsJson.ToResponse(movie.StreamingCatalog),
            CreatedAt = movie.CreatedAt,
            UpdatedAt = movie.UpdatedAt,
            Genres = movie.Genres.Select(ToResponse).ToList(),
            Reviews = movie.Reviews.Select(review => ToResponse(review)).ToList()
        };
    }

    public static ReviewResponse ToResponse(Review review, User? author = null)
    {
        author ??= review.User;
        return new ReviewResponse
        {
            Id = review.Id,
            MovieId = review.MovieId,
            UserId = review.UserId,
            UserName = author?.Name ?? string.Empty,
            UserAvatarUrl = author?.AvatarUrl,
            Rating = review.Rating.Value,
            Comment = review.Comment,
            HasSpoiler = review.HasSpoiler,
            CreatedAt = review.CreatedAt,
            UpdatedAt = review.UpdatedAt
        };
    }
}
