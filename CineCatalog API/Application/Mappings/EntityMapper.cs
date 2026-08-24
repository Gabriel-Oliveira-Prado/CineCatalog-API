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
            Email = user.Email,
            AvatarUrl = user.AvatarUrl,
            CreatedAt = user.CreatedAt,
            UpdatedAt = user.UpdatedAt,
            IsActive = user.IsActive
        };
    }

    public static GenreResponse ToResponse(Genre genre)
    {
        return new GenreResponse
        {
            Id = genre.Id,
            Name = genre.Name
        };
    }

    public static Movie ToEntity(MovieCreateRequest request)
    {
        var movie = new Movie();
        ApplyValues(request, movie);
        return movie;
    }

    public static void Apply(MovieUpdateRequest request, Movie movie)
    {
        movie.Title = request.Title;
        movie.Description = request.Description;
        movie.Synopsis = request.Synopsis;
        movie.Director = request.Director;
        movie.Cast = request.Cast;
        movie.ReleaseYear = request.ReleaseYear;
        movie.DurationMinutes = request.DurationMinutes;
        movie.Rating = request.Rating;
        movie.ImageUrl = request.ImageUrl;
        movie.TrailerUrl = request.TrailerUrl;
        movie.StreamingPlatforms = request.StreamingPlatforms;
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
            StreamingPlatforms = StreamingPlatformsJson.Deserialize(movie.StreamingPlatforms),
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
            StreamingPlatforms = StreamingPlatformsJson.Deserialize(movie.StreamingPlatforms),
            CreatedAt = movie.CreatedAt,
            UpdatedAt = movie.UpdatedAt,
            Genres = movie.Genres.Select(ToResponse).ToList(),
            Reviews = movie.Reviews.Select(ToResponse).ToList()
        };
    }

    public static ReviewResponse ToResponse(Review review)
    {
        return new ReviewResponse
        {
            Id = review.Id,
            MovieId = review.MovieId,
            UserId = review.UserId,
            UserName = review.User?.Name ?? string.Empty,
            UserAvatarUrl = review.User?.AvatarUrl,
            Rating = review.Rating,
            Comment = review.Comment,
            CreatedAt = review.CreatedAt,
            UpdatedAt = review.UpdatedAt
        };
    }

    private static void ApplyValues(MovieCreateRequest request, Movie movie)
    {
        movie.Title = request.Title;
        movie.Description = request.Description;
        movie.Synopsis = request.Synopsis;
        movie.Director = request.Director;
        movie.Cast = request.Cast;
        movie.ReleaseYear = request.ReleaseYear;
        movie.DurationMinutes = request.DurationMinutes;
        movie.Rating = request.Rating;
        movie.ImageUrl = request.ImageUrl;
        movie.TrailerUrl = request.TrailerUrl;
        movie.StreamingPlatforms = request.StreamingPlatforms;
    }
}
