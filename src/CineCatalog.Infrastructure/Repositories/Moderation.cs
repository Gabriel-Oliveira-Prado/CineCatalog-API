using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Infrastructure.Data;
using CineCatalog_API.Infrastructure.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CineCatalog_API.Infrastructure.Repositories;

public sealed class ReviewReport
{
    public Guid Id { get; set; }
    public Guid ReviewId { get; set; }
    public Review Review { get; set; } = null!;
    public Guid ReporterId { get; set; }
    public string Reason { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public bool Resolved { get; set; }
}

public sealed class ReportConfiguration : IEntityTypeConfiguration<ReviewReport>
{
    public void Configure(EntityTypeBuilder<ReviewReport> b)
    {
        b.ToTable("ReviewReports");
        b.HasIndex(x => new { x.Resolved, x.CreatedAt });
        b.Property(x => x.Resolved).IsConcurrencyToken();
        b.HasIndex(x => new { x.ReviewId, x.ReporterId }).IsUnique();
        b.Property(x => x.Reason).HasMaxLength(32);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ReporterId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class Moderation(CineCatalogDbContext db) : IModeration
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

    public async Task<AdminPage> ListAsync(string section, string search, int page, string? filter, CancellationToken ct)
    {
        const int size = 12;
        Guid? account = section is "audit" or "comments" && Guid.TryParse(filter, out var target) ? target : null;
        if (page is < 1 or > 100000 || search.Length > 100) throw new BadRequestException("Filtro inválido.");
        // Não execute uma leitura global de avaliações, nem para clientes antigos.
        if (section == "comments" && account is null) return new([], false);
        var prefix = search.Trim().ToUpperInvariant();
        if (section == "comment-authors" && prefix.Length < 2)
            throw new BadRequestException("Informe ao menos dois caracteres do nome.");
        // Sem pesquisa não há varredura de contas, filmes ou eventos. A fila de
        // denúncias só abre para um estado escolhido explicitamente.
        if ((section is "users" or "movies" || (section == "audit" && account is null)) && prefix.Length < 2)
            return new([], false);
        if (section == "reports" && filter is not ("pending" or "closed")) return new([], false);
        var eventId = Guid.TryParse(search, out var parsed) ? parsed : (Guid?)null;
        // A projeção não expõe e-mails, tokens, hashes ou dados do denunciante.
        IQueryable<AdminItem> rows = section switch
        {
            "users" => db.Users.Where(x => x.NameKey.StartsWith(prefix))
                .Where(x => filter == "admin" ? x.AccessLevel == AccountLevel.Administrator :
                    filter == "suspended" ? !x.IsActive : filter != "active" || x.IsActive)
                .OrderBy(x => x.NameKey)
                .Select(x => new AdminItem(x.Id, x.Name, null, x.IsActive, null, null, x.CreatedAt, x.AvatarUrl,
                    x.AccessLevel == AccountLevel.Administrator ? "Administrador" :
                    x.AccessLevel == AccountLevel.Support ? "Suporte" :
                    x.AccessLevel == AccountLevel.Moderator ? "Moderador" : "Membro",
                    x.AccessLevel == AccountLevel.Administrator, null)),
            "movies" => db.Movies.Where(x => x.Title.StartsWith(search)).OrderBy(x => x.Title).ThenBy(x => x.Id)
                .Select(x => new AdminItem(x.Id, x.Title, x.Synopsis, true, null, null, x.CreatedAt, x.ImageUrl,
                    x.Director, false, null)),
            "comment-authors" => db.Users.Where(x => x.NameKey.StartsWith(prefix))
                .OrderBy(x => x.NameKey)
                .Select(x => new AdminItem(x.Id, x.Name, null, x.IsActive, null, null, null,
                    x.AvatarUrl, null, false, null)),
            "comments" => db.Reviews.Where(x => x.UserId == account && x.Comment != "")
                .OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id)
                .Select(x => new AdminItem(x.Id, x.Movie.Title + " · " + x.User.Name, x.Comment, true, x.Id, null,
                    x.CreatedAt, x.Movie.ImageUrl, x.HasSpoiler ? "Spoiler" : null, false, x.MovieId)),
            "reports" => Reports.Where(x => x.Resolved == (filter == "closed")
                    && (prefix == "" || x.Review.Movie.Title.StartsWith(search) || x.Review.User.NameKey.StartsWith(prefix)))
                .OrderBy(x => x.CreatedAt).ThenBy(x => x.Id)
                .Select(x => new AdminItem(x.Id, x.Review.Movie.Title + " · " + x.Review.User.Name,
                    x.Review.Comment, !x.Resolved, x.ReviewId, x.Reason, x.CreatedAt, x.Review.Movie.ImageUrl,
                    x.Resolved ? "Encerrada" : "Pendente", false, x.Review.MovieId)),
            "audit" => from entry in db.Set<AdminEvent>()
                where account == null || entry.TargetId == account || entry.ActorId == account
                join actor in db.Users on entry.ActorId equals actor.Id into authors
                from author in authors.DefaultIfEmpty()
                where account != null || entry.Operation.StartsWith(search) || author.NameKey.StartsWith(prefix)
                    || entry.TargetId == eventId
                orderby entry.CreatedAt descending, entry.Id
                select new AdminItem(entry.Id, entry.Operation, null, false, null, entry.Reason, entry.CreatedAt,
                    null, author == null ? "Conta excluída" : author.Name, true, entry.TargetId),
            _ => throw new BadRequestException("Seção inválida.")
        };
        var items = await rows.Skip((page - 1) * size).Take(size + 1).ToListAsync(ct);
        return new(items.Take(size).ToList(), items.Count > size);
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
