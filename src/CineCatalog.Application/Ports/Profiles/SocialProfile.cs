using CineCatalog_API.Application.DTOs.Pagination;

namespace CineCatalog_API.Application.Ports;

/// <summary>Dados preparados para a tela de perfil de acordo com o visitante.</summary>
public record SocialProfile(ProfileIdentity Person, PagedResult<ProfileMovie>? Favorites, PagedResult<ProfileReview> Reviews,
    ProfileStats Stats, IReadOnlyList<RecentComment> RecentComments, IReadOnlyList<ProfileMovie> Highlights, int Followers,
    bool HasMoreComments, bool ShareFavorites, IReadOnlyList<ProfileMovie> Recommendations, IReadOnlyList<ProfileDay> Activity,
    IReadOnlyList<ProfileList> Lists, IReadOnlyList<ProfileTier> Tiers, int FollowingCount);
