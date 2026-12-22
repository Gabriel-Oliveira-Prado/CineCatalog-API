using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.DTOs.Pagination;

namespace CineCatalog_API.Application.Ports;

public record ProfileIdentity(Guid Id, string Name, string? AvatarUrl, string? Bio = null, Guid? CoverVersion = null);
public record ProfileMovie(Guid Id, string Title, string ImageUrl, int ReleaseYear, double AverageRating = 0);
public record ProfileReview(Guid MovieId, string MovieTitle, string ImageUrl, int ReleaseYear, int Rating, string Comment, DateTime ActivityAt, bool HasSpoiler,
    double AverageRating, int ReviewsCount);
public record ProfileTier(int Rating, int TotalCount, IReadOnlyList<ProfileReview> Items);
public record RecentComment(Guid MovieId, string Title, string ImageUrl, string Comment, int Rating, DateTime Date, bool Edited, bool HasSpoiler, Guid ReviewId);
public record ProfileStats(int Rated, double Average, long Minutes, int KnownDurations, string[] Genres,
    int DistinctMovies, bool IncludesFavorites);
public record ProfileDay(DateTime Date, int Count);
public record CommentPage(IReadOnlyList<RecentComment> Items, bool HasNextPage);
public record ProfileList(Guid Id, string Name, int Count);
public record SocialProfile(ProfileIdentity Person, PagedResult<ProfileMovie>? Favorites, PagedResult<ProfileReview> Reviews,
    ProfileStats Stats, IReadOnlyList<RecentComment> RecentComments, IReadOnlyList<ProfileMovie> Highlights, int Followers,
    bool HasMoreComments, bool ShareFavorites, IReadOnlyList<ProfileMovie> Recommendations, IReadOnlyList<ProfileDay> Activity,
    IReadOnlyList<ProfileList> Lists, IReadOnlyList<ProfileTier> Tiers, int FollowingCount);

public interface ISocialProfiles
{
    Task<PagedResult<ProfileMovie>> PublicListAsync(Guid id, Guid listId, int page, CancellationToken ct);
    Task<CommentPage> CommentsAsync(Guid id, int page, CancellationToken ct, bool oldest = false);
    Task RecommendAsync(Guid owner, Guid[] movies, CancellationToken ct);
    Task<SocialProfile?> ReadAsync(Guid id, int favoritesPage, int reviewsPage, CancellationToken ct, int? stars = null, bool own = false);
}
