using CineCatalog_API.Application.DTOs.Common;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CineCatalog_API.Infrastructure.Repositories;

public sealed class ActivityEntry
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid UserId { get; init; }
    public Guid MovieId { get; init; }
    public string Kind { get; init; } = "";
    public DateTime ActivityAt { get; init; } = DateTime.UtcNow;
    public Movie Movie { get; init; } = null!;
}

public sealed class ActivityConfiguration : IEntityTypeConfiguration<ActivityEntry>
{
    public void Configure(EntityTypeBuilder<ActivityEntry> b)
    {
        b.ToTable("AccountActivity");
        b.HasKey(e => e.Id);
        b.Property(e => e.Kind).HasMaxLength(24);
        b.HasIndex(e => new {e.UserId, e.ActivityAt, e.Id});
        b.HasOne<User>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(e => e.Movie).WithMany().HasForeignKey(e => e.MovieId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class AccountActivity(CineCatalogDbContext db) : IAccountActivity
{
    public async Task<PagedResult<ActivityItem>> ListAsync(Guid userId, int page, CancellationToken ct, string? group=null)
    {
        const int size = 20;
        var rows = db.Set<ActivityEntry>().AsNoTracking().Where(e => e.UserId == userId);
        rows=group switch {
            "films"=>rows.Where(e=>e.Kind=="opened"),
            "favorites"=>rows.Where(e=>e.Kind=="favorited" || e.Kind=="unfavorited"),
            "watchlist"=>rows.Where(e=>e.Kind=="saved" || e.Kind=="unsaved"),
            "reviews"=>rows.Where(e=>e.Kind=="reviewed" || e.Kind=="reviewEdited" || e.Kind=="reviewRemoved"),
            _=>rows
        };
        var count = await rows.CountAsync(ct);
        var items = await rows.OrderByDescending(e => e.ActivityAt).ThenByDescending(e => e.Id)
            .Skip((page-1)*size).Take(size)
            .Select(e => new ActivityItem(e.Id, e.MovieId, e.Movie.Title, e.Kind, e.ActivityAt)).ToListAsync(ct);
        return new(items, count, page, size);
    }

    public async Task<bool> RecordOpenAsync(Guid userId, Guid movieId, CancellationToken ct)
    {
        if (!await db.Movies.AnyAsync(m => m.Id == movieId, ct)) return false;
        var since = DateTime.UtcNow.AddMinutes(-1);
        if (!await db.Set<ActivityEntry>().AnyAsync(e => e.UserId == userId && e.MovieId == movieId && e.Kind == "opened" && e.ActivityAt > since, ct))
        {
            db.Add(new ActivityEntry {UserId=userId, MovieId=movieId, Kind="opened"});
            await db.SaveChangesAsync(ct);
        }
        return true;
    }

    // Same transaction as the user's change. Never persist a second copy of the comment.
    internal static void Capture(DbContext db)
    {
        var entries = db.ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToArray();
        var removedUsers = entries.Where(e => e.Entity is User && e.State == EntityState.Deleted).Select(e => ((User)e.Entity).Id).ToHashSet();
        var removedMovies = entries.Where(e => e.Entity is Movie && e.State == EntityState.Deleted).Select(e => ((Movie)e.Entity).Id).ToHashSet();
        var pending = entries.Where(e => e.Entity is ActivityEntry && e.State == EntityState.Added)
            .Select(e => (ActivityEntry)e.Entity).Select(e => (e.UserId,e.MovieId,e.Kind)).ToHashSet();
        foreach (var e in entries)
        {
            var deleted = e.State == EntityState.Deleted;
            var (user, movie, kind) = e.Entity switch {
                Favorite f => (f.UserId, f.MovieId, deleted ? "unfavorited" : "favorited"),
                WatchlistEntry w => (w.UserId, w.MovieId, deleted ? "unsaved" : "saved"),
                Review r => (r.UserId, r.MovieId, deleted ? "reviewRemoved" : e.State == EntityState.Added ? "reviewed" : "reviewEdited"),
                _ => (Guid.Empty, Guid.Empty, "")
            };
            if (kind.Length > 0 && !removedUsers.Contains(user) && !removedMovies.Contains(movie) && pending.Add((user,movie,kind)))
                db.Add(new ActivityEntry {UserId=user, MovieId=movie, Kind=kind});
        }
    }
}
