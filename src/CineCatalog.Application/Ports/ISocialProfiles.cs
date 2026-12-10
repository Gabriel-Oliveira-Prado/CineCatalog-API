using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.DTOs.Common;

namespace CineCatalog_API.Application.Ports;

public record ProfileIdentity(Guid Id, string Name, string? AvatarUrl);
public record ProfileMovie(Guid Id, string Title, string ImageUrl, int ReleaseYear);
public record SocialProfile(ProfileIdentity Person, PagedResult<ProfileMovie>? Favorites, PagedResult<ReviewActivity> Reviews);

public interface ISocialProfiles
{
    Task<SocialProfile?> ReadAsync(Guid id, int favoritesPage, int reviewsPage, CancellationToken ct);
    Task<PagedResult<ProfileIdentity>> FindAsync(string name, int page, CancellationToken ct);
}
