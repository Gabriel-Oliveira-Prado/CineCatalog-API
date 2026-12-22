using CineCatalog_API.Application.DTOs.Pagination;

namespace CineCatalog_API.Application.Ports;

public record PersonalList(Guid Id, string Name, List<ProfileMovie> Movies, bool IsPublic, long OrderVersion);
public record FollowedPerson(Guid Id, string Name, string? AvatarUrl);
public record FeedItem(Guid Id, FollowedPerson Author, ProfileMovie Movie, int Rating, string Comment,
    bool HasSpoiler, DateTime Date, bool Edited);

// Todos os comandos recebem o titular autenticado em separado dos parâmetros públicos.
public interface ICommunity
{
    Task<List<PersonalList>> ListsAsync(Guid owner, CancellationToken ct);
    Task<Guid> SaveListAsync(Guid owner, Guid? id, string name, CancellationToken ct, Guid? firstMovie = null);
    Task ReorderAsync(Guid owner, Guid id, long version, Guid[] ids, CancellationToken ct);
    Task SetVisibilityAsync(Guid owner, Guid id, bool isPublic, CancellationToken ct);
    Task DeleteListAsync(Guid owner, Guid id, CancellationToken ct);
    Task SetMembershipAsync(Guid owner, Guid listId, Guid movieId, bool include, CancellationToken ct);
    Task SetHighlightsAsync(Guid owner, Guid[] ids, CancellationToken ct);
    Task SetFollowAsync(Guid owner, Guid author, bool follow, CancellationToken ct);
    Task<Guid> CopyAsync(Guid owner, Guid list, string name, CancellationToken ct);
    Task<Relation> RelationAsync(Guid owner, Guid author, CancellationToken ct);
    Task<PeoplePage> PeopleAsync(Guid owner, string group, string? search, Guid? after, CancellationToken ct);
    Task RemoveFollowerAsync(Guid owner, Guid follower, CancellationToken ct);
    Task<PagedResult<FeedItem>> FeedAsync(Guid owner, int page, CancellationToken ct);
}
