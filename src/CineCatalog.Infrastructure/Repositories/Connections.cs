using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CineCatalog_API.Infrastructure.Repositories;

public sealed partial class Community
{
    private IQueryable<Follow> Links => db.Set<Follow>().AsNoTracking();

    public async Task<Relation> RelationAsync(Guid owner, Guid author, CancellationToken ct) =>
        await db.Users.AsNoTracking().Where(u => u.IsActive && u.Id == author)
            .Select(u => new Relation(Links.Any(f => f.FollowerId == owner && f.AuthorId == u.Id),
                Links.Any(f => f.FollowerId == u.Id && f.AuthorId == owner))).SingleOrDefaultAsync(ct)
            ?? throw new NotFoundException("Perfil não encontrado.");

    // Só o titular pode ver suas relações. A busca pública projeta apenas os dados do perfil.
    public async Task<PeoplePage> PeopleAsync(Guid owner, string group, string? search, Guid? after, CancellationToken ct)
    {
        const int size = 24;
        var term = search?.Trim().ToUpperInvariant() ?? "";
        var links = Links;
        var users = db.Users.AsNoTracking().Where(u => u.Id != owner && u.IsActive);
        users = group switch
        {
            "followers" => users.Where(u => links.Any(f => f.AuthorId == owner && f.FollowerId == u.Id)),
            "following" => users.Where(u => links.Any(f => f.FollowerId == owner && f.AuthorId == u.Id)),
            "search" when term.Length >= 2 => users,
            _ => throw new BadRequestException("Escolha uma conexão ou digite pelo menos dois caracteres.")
        };
        if (term.Length != 0) users = users.Where(u => u.NameKey.Contains(term));
        if (after is Guid id) users = users.Where(u => u.Id.CompareTo(id) > 0);
        var rows = await users.OrderBy(u => u.Id).Take(size + 1)
            .Select(u => new Connection(u.Id,u.Name,u.AvatarUrl,
                links.Any(f => f.FollowerId == owner && f.AuthorId == u.Id),
                links.Any(f => f.AuthorId == owner && f.FollowerId == u.Id))).ToListAsync(ct);
        return new(rows.Take(size).ToList(), rows.Count > size ? rows[size - 1].Id : null);
    }

    public Task RemoveFollowerAsync(Guid owner, Guid follower, CancellationToken ct) =>
        SetFollowAsync(follower, owner, false, ct);
}
