using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Infrastructure.Data;
using CineCatalog_API.Infrastructure.Catalog;
using Microsoft.EntityFrameworkCore;

namespace CineCatalog_API.Infrastructure.Repositories;

public sealed partial class Moderation(CineCatalogDbContext db) : IModeration
{
    private DbSet<ReviewReport> Reports => db.Set<ReviewReport>();

    public async Task LogAsync(Guid actor,string operation,CancellationToken ct)
    {
        db.Add(AdminEvent.Record(actor,actor,operation,DateTime.UtcNow));
        await db.SaveChangesAsync(ct);
    }

    public async Task<AdminOverview> OverviewAsync(CancellationToken ct)
    {
        var start = DateTime.UtcNow.Date.AddDays(-6);
        var reviews = await db.Reviews.Where(x => x.CreatedAt >= start).GroupBy(x => x.CreatedAt.Date)
            .Select(g => new { Day = g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Day, x => x.Count, ct);
        var users = await db.Users.Where(x => x.CreatedAt >= start).GroupBy(x => x.CreatedAt.Date)
            .Select(g => new { Day = g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Day, x => x.Count, ct);
        var days = Enumerable.Range(0, 7).Select(i => start.AddDays(i))
            .Select(d => new ActivityDay(d, reviews.GetValueOrDefault(d), users.GetValueOrDefault(d))).ToList();
        return new(await db.Users.CountAsync(ct), await db.Users.CountAsync(x => !x.IsActive, ct),
            await db.Movies.CountAsync(ct), await db.Reviews.CountAsync(x => x.Comment != "", ct),
            await Reports.CountAsync(x => !x.Resolved, ct),
            await db.Set<PopularMovie>().MaxAsync(x => (DateTime?)x.UpdatedAt, ct), days);
    }

    private async Task<User> ManageableUser(Guid actor, Guid user, CancellationToken ct)
    {
        var target = await db.Users.SingleOrDefaultAsync(x => x.Id == user, ct)
            ?? throw new NotFoundException("Conta não encontrada.");
        if (actor == user || target.AccessLevel == AccountLevel.Administrator)
            throw new ForbiddenException("Não é possível alterar uma conta administrativa.");
        return target;
    }

    public async Task ChangeRoleAsync(Guid actor, Guid user, string role, CancellationToken ct)
    {
        var target = await ManageableUser(actor,user,ct);
        var level = role switch {
            "Standard" => AccountLevel.Standard, "Support" => AccountLevel.Support,
            "Moderator" => AccountLevel.Moderator, _ => throw new BadRequestException("Função inválida.")
        };
        if (level == target.AccessLevel) throw new ConflictException("A conta já possui essa função.");
        target.ChangeTeamRole(level,DateTime.UtcNow);
        await db.SaveChangesAsync(ct);
    }

    public async Task EndSessionAsync(Guid actor, Guid user, CancellationToken ct)
    {
        var target = await ManageableUser(actor, user, ct);
        if (target.AccessLevel != AccountLevel.Standard &&
            !await db.Users.AnyAsync(x => x.Id == actor && x.AccessLevel == AccountLevel.Administrator,ct))
            throw new ForbiddenException("Conta protegida.");
        target.RevokeSession(DateTime.UtcNow);
        await db.SaveChangesAsync(ct);
    }

    public async Task SetActiveAsync(Guid actor, Guid user, bool active, CancellationToken ct)
    {
        var target = await ManageableUser(actor, user, ct);
        if (active == target.IsActive) throw new ConflictException("A conta já está neste estado.");
        target.SetActive(active, DateTime.UtcNow);
        await db.SaveChangesAsync(ct);
    }

    public async Task CorrectAsync(Guid movie, string synopsis, CancellationToken ct)
    {
        var target = await db.Movies.SingleOrDefaultAsync(x => x.Id == movie, ct)
            ?? throw new NotFoundException("Filme não encontrado.");
        target.CorrectSynopsis(synopsis, DateTime.UtcNow);
        await db.SaveChangesAsync(ct);
    }

    public async Task ReportAsync(Guid actor, Guid review, string reason, CancellationToken ct)
    {
        if (reason is not ("Spam" or "Ofensa" or "Spoiler" or "Outro"))
            throw new BadRequestException("Selecione um motivo.");
        if (!await db.Reviews.AnyAsync(r => r.Id == review && r.UserId != actor && r.Comment != "", ct))
            throw new BadRequestException("Comentário indisponível para denúncia.");
        if (await Reports.AnyAsync(x => x.ReviewId == review && x.ReporterId == actor, ct)) return;
        Reports.Add(new() { ReviewId = review, ReporterId = actor, Reason = reason, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync(ct);
    }

    public async Task ResolveAsync(Guid report, CancellationToken ct)
    {
        var item = await Reports.SingleOrDefaultAsync(x => x.Id == report, ct)
            ?? throw new NotFoundException("Denúncia não encontrada.");
        item.Resolved = true;
        await db.SaveChangesAsync(ct);
    }

    public async Task RemoveCommentAsync(Guid review, CancellationToken ct)
    {
        var item = await db.Reviews.SingleOrDefaultAsync(x => x.Id == review, ct)
            ?? throw new NotFoundException("Avaliação não encontrada.");
        item.RemoveComment(DateTime.UtcNow);
        foreach (var report in await Reports.Where(x => x.ReviewId == review && !x.Resolved).ToListAsync(ct))
            report.Resolved = true;
        await db.SaveChangesAsync(ct);
    }
}
