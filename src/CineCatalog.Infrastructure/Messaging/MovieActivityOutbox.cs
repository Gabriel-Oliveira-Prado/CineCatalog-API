using CineCatalog_API.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CineCatalog_API.Infrastructure.Messaging;

// Invalidation, not a delta: consumers re-read film statistics. Duplicate or out-of-order delivery is harmless.
[Index(nameof(CreatedAt), nameof(Id))]
public sealed class MovieActivityOutbox
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid MovieId { get; init; }
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
}

public sealed class MovieActivityInterceptor : SaveChangesInterceptor
{
    private static void Capture(DbContext? db)
    {
        if (db is null) return;
        var pending = db.ChangeTracker.Entries<MovieActivityOutbox>()
            .Where(e => e.State == EntityState.Added).Select(e => e.Entity.MovieId).ToHashSet();
        var ids = db.ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Select(e => e.Entity switch { Favorite f => f.MovieId, Review r => r.MovieId, _ => Guid.Empty })
            .Where(id => id != Guid.Empty && !pending.Contains(id)).Distinct().ToArray();
        db.AddRange(ids.Select(id => new MovieActivityOutbox { MovieId = id }));
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData data, InterceptionResult<int> result)
    { Capture(data.Context); return result; }
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data, InterceptionResult<int> result, CancellationToken ct = default)
    { Capture(data.Context); return ValueTask.FromResult(result); }
}
