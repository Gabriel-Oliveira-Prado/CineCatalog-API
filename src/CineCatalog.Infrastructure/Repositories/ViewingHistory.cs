using CineCatalog_API.Application.DTOs.Pagination;
using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CineCatalog_API.Infrastructure.Repositories;

public sealed class FilmView
{
    public Guid UserId { get; init; }
    public Guid MovieId { get; init; }
    public Movie Movie { get; init; } = null!;
    public DateTime At { get; init; } = DateTime.UtcNow;
}
public sealed class QueryHistory
{
    public Guid UserId { get; init; }
    public string Key { get; init; } = "";
    public string Term { get; set; } = "";
    public DateTime At { get; set; }
}

public sealed class HistoryConfig : IEntityTypeConfiguration<FilmView>, IEntityTypeConfiguration<QueryHistory>
{
    public void Configure(EntityTypeBuilder<FilmView> b)
    {
        b.ToTable("WatchedMovies");
        b.HasKey(x => new { x.UserId, x.MovieId });
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        b.HasOne(x => x.Movie).WithMany().HasForeignKey(x => x.MovieId);
        b.HasIndex(x => new { x.UserId, x.At, x.MovieId });
    }
    public void Configure(EntityTypeBuilder<QueryHistory> b)
    {
        b.ToTable("RecentSearches");
        b.HasKey(x => new { x.UserId, x.Key });
        b.Property(x => x.Key).HasMaxLength(200);
        b.Property(x => x.Term).HasMaxLength(200);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        b.HasIndex(x => new { x.UserId, x.At });
    }
}

// Histórico privado: uma linha por título assistido e, no máximo, 20 buscas recentes.
public sealed class ViewingHistory(CineCatalogDbContext db) : IViewingHistory
{
    private IQueryable<QueryHistory> Terms(Guid user) =>
        db.Set<QueryHistory>().Where(x => x.UserId == user).OrderByDescending(x => x.At).ThenBy(x => x.Key);
    public Task<List<RecentSearch>> Searches(Guid user, CancellationToken ct) =>
        Terms(user).Take(20).Select(x => new RecentSearch(x.Term, x.At)).ToListAsync(ct);

    public async Task Remember(Guid user, string term, CancellationToken ct)
    {
        term = string.Join(' ',term.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries));
        if (term.Length is < 2 or > 200 || term.Any(char.IsControl))
            throw new BadRequestException("Pesquisa inválida.");
        var key = term.ToUpperInvariant();
        var entry = await db.Set<QueryHistory>().SingleOrDefaultAsync(x => x.UserId == user && x.Key == key,ct)
            ?? db.Add(new QueryHistory { UserId = user, Key = key }).Entity;
        entry.Term = term;
        entry.At = DateTime.UtcNow;
        db.RemoveRange(await Terms(user).Where(x => x.Key != key).Skip(19).ToListAsync(ct));
        await db.SaveChangesAsync(ct);
    }

    public async Task Clear(Guid user, CancellationToken ct)
    {
        db.RemoveRange(await Terms(user).ToListAsync(ct));
        await db.SaveChangesAsync(ct);
    }

    public Task<bool> Seen(Guid user, Guid film, CancellationToken ct) =>
        db.Set<FilmView>().AnyAsync(x => x.UserId == user && x.MovieId == film,ct);

    public async Task Mark(Guid user, Guid film, bool watched, CancellationToken ct)
    {
        var row = await db.Set<FilmView>().FindAsync([user,film],ct);
        if (watched == (row != null)) return;
        if (watched)
        {
            if (!await db.Movies.AnyAsync(x => x.Id == film,ct)) throw new NotFoundException("Filme não encontrado.");
            db.Add(new FilmView { UserId = user, MovieId = film });
        }
        else db.Remove(row!);
        await db.SaveChangesAsync(ct);
    }
    public async Task<PagedResult<ActivityItem>> Watched(Guid user, int page, CancellationToken ct)
    {
        var rows = db.Set<FilmView>().Where(x => x.UserId == user);
        var items = await rows.OrderByDescending(x => x.At).ThenBy(x => x.MovieId)
            .Skip((page-1)*20).Take(20)
            .Select(x => new ActivityItem(x.MovieId,x.MovieId,x.Movie.Title,"watched",x.At)).ToListAsync(ct);
        return new(items,await rows.CountAsync(ct),page,20);
    }
}
