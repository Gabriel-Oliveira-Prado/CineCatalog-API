using CineCatalog_API.Application.DTOs.Pagination;
using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Domain.Exceptions;
using CineCatalog_API.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CineCatalog_API.Infrastructure.Repositories;

public sealed partial class Community(CineCatalogDbContext db) : ICommunity
{
    private IQueryable<MovieList> Owned(Guid owner) => db.Set<MovieList>().Where(l => l.UserId == owner);

    public Task<List<PersonalList>> ListsAsync(Guid owner, CancellationToken ct) =>
        Owned(owner).AsNoTracking().OrderBy(l => l.Name)
            .Select(l => new PersonalList(l.Id, l.Name, l.Items.OrderBy(i => i.Position).ThenBy(i => i.MovieId).Select(i => i.Movie)
                .Select(m => new ProfileMovie(m.Id, m.Title, m.ImageUrl, m.ReleaseYear, m.AverageRating)).ToList(), l.IsPublic, l.OrderVersion))
            .ToListAsync(ct);

    public async Task<Guid> SaveListAsync(Guid owner, Guid? id, string name, CancellationToken ct, Guid? firstMovie = null)
    {
        MovieList list;
        if (id.HasValue)
        {
            list = await Owned(owner).SingleOrDefaultAsync(l => l.Id == id, ct)
                ?? throw new NotFoundException("Playlist não encontrada.");
            list.Rename(name);
        }
        else
        {
            list = MovieList.Create(owner, name);
            // Ao criar pela ficha, gravar a lista e seu primeiro item na mesma transação.
            if (firstMovie is Guid movieId)
            {
                var movie = await db.Movies.FindAsync([movieId], ct) ?? throw new NotFoundException("Filme não encontrado.");
                list.SetMembership(movie, true);
            }
            db.Add(list);
        }
        if (await Owned(owner).AnyAsync(l => l.Id != list.Id && l.Name.ToLower() == list.Name.ToLower(), ct))
            throw new ConflictException("Você já tem uma playlist com esse nome.");
        await db.SaveChangesAsync(ct);
        return list.Id;
    }

    public async Task<Guid> CopyAsync(Guid owner, Guid list, string name, CancellationToken ct)
    {
        var source = await db.Set<MovieList>().AsNoTracking().Include(l => l.Items)
            .SingleOrDefaultAsync(l => l.Id == list && l.IsPublic && db.Users.Any(u => u.Id == l.UserId && u.IsActive), ct)
            ?? throw new NotFoundException("Playlist pública não encontrada.");
        var copy = source.CopyFor(owner, name);
        if (await Owned(owner).AnyAsync(l => l.Name.ToLower() == copy.Name.ToLower(), ct))
            throw new ConflictException("Você já tem uma playlist com esse nome.");
        db.Add(copy);
        await db.SaveChangesAsync(ct);
        return copy.Id;
    }

    public async Task ReorderAsync(Guid owner, Guid id, long version, Guid[] ids, CancellationToken ct)
    {
        var list = await Owned(owner).Include(l => l.Items).SingleOrDefaultAsync(l => l.Id == id, ct)
            ?? throw new NotFoundException("Playlist não encontrada.");
        if (list.OrderVersion != version)
            throw new ConflictException("A playlist mudou. Reabra a ordenação antes de tentar novamente.");
        list.Reorder(ids);
        await db.SaveChangesAsync(ct);
    }

    public async Task SetVisibilityAsync(Guid owner, Guid id, bool isPublic, CancellationToken ct)
    {
        var list = await Owned(owner).SingleOrDefaultAsync(l => l.Id == id, ct)
            ?? throw new NotFoundException("Playlist não encontrada.");
        list.SetVisibility(isPublic);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteListAsync(Guid owner, Guid id, CancellationToken ct)
    {
        var list = await Owned(owner).SingleOrDefaultAsync(l => l.Id == id, ct)
            ?? throw new NotFoundException("Playlist não encontrada.");
        db.Remove(list);
        await db.SaveChangesAsync(ct);
    }

    public async Task SetMembershipAsync(Guid owner, Guid listId, Guid movieId, bool include, CancellationToken ct)
    {
        var list = await Owned(owner).Include(l => l.Items).SingleOrDefaultAsync(l => l.Id == listId, ct)
            ?? throw new NotFoundException("Playlist não encontrada.");
        var movie = await db.Movies.FindAsync([movieId], ct) ?? throw new NotFoundException("Filme não encontrado.");
        list.SetMembership(movie, include);
        await db.SaveChangesAsync(ct);
    }

    public async Task SetHighlightsAsync(Guid owner, Guid[] ids, CancellationToken ct)
    {
        var rows = FavoriteHighlight.Select(owner, ids);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (ids.Length > 0 && await db.Favorites.CountAsync(f => f.UserId == owner && ids.Contains(f.MovieId), ct) != ids.Length)
            throw new DomainValidationException("Só é possível destacar os seus favoritos.");
        // A troca de ordem é atômica e não colide com as posições ocupadas.
        await db.Set<FavoriteHighlight>().Where(h => h.UserId == owner).ExecuteDeleteAsync(ct);
        db.AddRange(rows);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public async Task SetFollowAsync(Guid owner, Guid author, bool follow, CancellationToken ct)
    {
        var follows = db.Set<Follow>();
        var existing = await follows.FindAsync([owner, author], ct);
        if (follow && existing is null)
        {
            if (!await db.Users.AnyAsync(u => u.Id == author && u.IsActive, ct))
                throw new NotFoundException("Perfil não encontrado.");
            follows.Add(Follow.Create(owner, author));
        }
        if (!follow && existing is not null) follows.Remove(existing);
        await db.SaveChangesAsync(ct);
    }

    private IQueryable<Follow> Followed(Guid owner) => db.Set<Follow>().AsNoTracking()
        .Where(f => f.FollowerId == owner && f.Author.IsActive);


    public async Task<PagedResult<FeedItem>> FeedAsync(Guid owner, int page, CancellationToken ct)
    {
        const int size = 12;
        var followed = Followed(owner);
        var query = db.Reviews.AsNoTracking().Where(r => followed.Any(f => f.AuthorId == r.UserId));
        var count = await query.CountAsync(ct);
        var items = await query.OrderByDescending(r => r.UpdatedAt ?? r.CreatedAt).ThenBy(r => r.Id)
            .Skip((page - 1) * size).Take(size)
            .Select(r => new FeedItem(r.Id, new FollowedPerson(r.UserId, r.User.Name, r.User.AvatarUrl),
                new ProfileMovie(r.MovieId, r.Movie.Title, r.Movie.ImageUrl, r.Movie.ReleaseYear, r.Movie.AverageRating),
                r.Rating.Value, r.Comment, r.HasSpoiler, r.UpdatedAt ?? r.CreatedAt, r.UpdatedAt != null))
            .ToListAsync(ct);
        return new PagedResult<FeedItem>(items, count, page, size);
    }
}
