using CineCatalog_API.Application.Administration;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Domain.ValueObjects;
using CineCatalog_API.Infrastructure.Catalog;
using CineCatalog_API.Infrastructure.Data;
using CineCatalog_API.Infrastructure.Repositories;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CineCatalog.Tests.Persistence;

public class CatalogAndAuditTests
{
    [Fact]
    public async Task Concurrent_page_loads_share_one_read_and_writes_invalidate_pending_reads()
    {
        using var cache = new CatalogCache();
        var count = 0;
        var gate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<int> Load() { Interlocked.Increment(ref count); return gate.Task; }
        var tasks = Enumerable.Range(1, 64)
            .Select(_ => cache.ReadAsync("page", TimeSpan.FromMinutes(1), Load)).ToArray();
        gate.SetResult(42);
        (await Task.WhenAll(tasks)).Should().OnlyContain(value => value == 42);
        count.Should().Be(1);
        cache.Stats.Coalesced.Should().Be(63);
        var pending = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var beforeWrite = cache.ReadAsync("film", TimeSpan.FromMinutes(1), () => pending.Task);
        cache.Invalidate();
        pending.SetResult(1);
        (await beforeWrite).Should().Be(1);
        (await cache.ReadAsync("film", TimeSpan.FromMinutes(1), () => Task.FromResult(2))).Should().Be(2);
        (await cache.ReadAsync("page", TimeSpan.FromMinutes(1), () => Task.FromResult(43))).Should().Be(43);
        await Assert.ThrowsAsync<IOException>(() => cache.ReadAsync("failed", TimeSpan.FromMinutes(1),
            () => Task.FromException<string>(new IOException())));
        (await cache.ReadAsync("failed", TimeSpan.FromMinutes(1), () => Task.FromResult("ok"))).Should().Be("ok");
    }

    [Fact]
    public async Task Audit_is_atomic_and_account_actions_are_protected()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var session = new AdminSession();
        await using var db = new CineCatalogDbContext(new DbContextOptionsBuilder<CineCatalogDbContext>()
            .UseSqlite(connection).Options, admin:session);
        await db.Database.EnsureCreatedAsync();
        var now = DateTime.UtcNow;
        var actor = User.Register(Guid.NewGuid(),"Gestor",EmailAddress.Create("actor@example.org"),"hash",now);
        var user = User.Register(Guid.NewGuid(),"Leitor",EmailAddress.Create("reader@example.org"),"hash",now);
        db.AddRange(actor,user);
        db.Entry(actor).Property(u => u.AccessLevel).CurrentValue = AccountLevel.Administrator;
        await db.SaveChangesAsync();
        var service = new Moderation(db);
        session.Authorize(actor.Id);
        session.SetReason("Spam");
        await service.SetActiveAsync(actor.Id,user.Id,false,default);
        var audit = (await service.AuditAsync("Gestor", null, 1, default)).Items.Single();
        audit.TargetId.Should().Be(user.Id);
        audit.Reason.Should().Be("Spam");
        (await service.AccountsAsync("", null, 1, default)).Items.Should().BeEmpty();
        (await service.AuditAsync("", null, 1, default)).Items.Should().BeEmpty();
        (await service.MoviesAsync("", 1, default)).Items.Should().BeEmpty();
        (await service.ReportsAsync("", null, 1, default)).Items.Should().BeEmpty();
        (await service.CommentsAsync(null, 1, default)).Items.Should().BeEmpty();
        (await service.AccountsAsync("L", null, 1, default)).Items.Should().BeEmpty();
        (await service.AuditAsync(null, user.Id, 1, default)).Items.Should().ContainSingle();
        (await service.AccountsAsync("le", "suspended", 1, default)).Items.Single().Id.Should().Be(user.Id);
        (await service.OverviewAsync(default)).Suspended.Should().Be(1);
        await Assert.ThrowsAsync<CineCatalog_API.Application.Exceptions.ForbiddenException>(
            () => service.EndSessionAsync(actor.Id,actor.Id,default));
        session.SetReason(null);
        await service.SetActiveAsync(actor.Id,user.Id,true,default);
        await service.EndSessionAsync(actor.Id,user.Id,default);
        (await db.Set<AdminEvent>().CountAsync()).Should().Be(3);
    }
}
