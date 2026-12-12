using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.DTOs.Common;

namespace CineCatalog_API.Application.Ports;

public record ProfileIdentity(Guid Id, string Name, string? AvatarUrl, string? Bio = null, Guid? CoverVersion = null);
public record ProfileMovie(Guid Id, string Title, string ImageUrl, int ReleaseYear, double AverageRating = 0);
public record ProfileReview(Guid MovieId, string MovieTitle, string ImageUrl, int ReleaseYear, int Rating, string Comment, DateTime ActivityAt);
public record SocialProfile(ProfileIdentity Person, PagedResult<ProfileMovie>? Favorites, PagedResult<ProfileReview> Reviews);

public interface ISocialProfiles
{
    Task<SocialProfile?> ReadAsync(Guid id, int favoritesPage, int reviewsPage, CancellationToken ct, int? stars = null);
}
