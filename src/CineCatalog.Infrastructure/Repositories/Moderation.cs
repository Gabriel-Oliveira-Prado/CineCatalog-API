using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Infrastructure.Data;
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
        b.HasIndex(x => new { x.ReviewId, x.ReporterId }).IsUnique();
        b.Property(x => x.Reason).HasMaxLength(32);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ReporterId).OnDelete(DeleteBehavior.NoAction);
    }
}

public sealed class Moderation(CineCatalogDbContext db) : IModeration
{
    private DbSet<ReviewReport> Reports => db.Set<ReviewReport>();

    public async Task<AdminPage> ListAsync(string section, string search, int page, CancellationToken ct)
    {
        const int size = 12;
        if (page is < 1 or > 100000 || search.Length > 100) throw new BadRequestException("Filtro inválido.");
        // A projeção não expõe e-mails, tokens, hashes ou dados do denunciante.
        IQueryable<AdminItem> rows = section switch
        {
            "users" => db.Users.Where(x => x.Name.Contains(search)).OrderBy(x => x.Name).ThenBy(x => x.Id)
                .Select(x => new AdminItem(x.Id, x.Name, null, x.IsActive, null, null)),
            "movies" => db.Movies.Where(x => x.Title.Contains(search)).OrderBy(x => x.Title).ThenBy(x => x.Id)
                .Select(x => new AdminItem(x.Id, x.Title, x.Synopsis, true, null, null)),
            "comments" => db.Reviews.Where(x => x.Comment != "" && (x.Movie.Title.Contains(search) || x.User.Name.Contains(search)))
                .OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id)
                .Select(x => new AdminItem(x.Id, x.Movie.Title + " · " + x.User.Name, x.Comment, true, x.Id, null)),
            "reports" => Reports.Where(x => !x.Resolved && (x.Review.Movie.Title.Contains(search) || x.Review.User.Name.Contains(search)))
                .OrderBy(x => x.CreatedAt).ThenBy(x => x.Id)
                .Select(x => new AdminItem(x.Id, x.Review.Movie.Title + " · " + x.Review.User.Name, x.Review.Comment, true, x.ReviewId, x.Reason)),
            _ => throw new BadRequestException("Seção inválida.")
        };
        var items = await rows.Skip((page - 1) * size).Take(size + 1).ToListAsync(ct);
        return new(items.Take(size).ToList(), items.Count > size);
    }

    public async Task SetActiveAsync(Guid actor, Guid user, bool active, CancellationToken ct)
    {
        if (actor == user || await db.Set<UserScreenRule>().AnyAsync(x =>
            x.UserId == user && x.ScreenKey == "admin" && x.Allowed, ct))
            throw new ForbiddenException("Não é possível alterar uma conta administrativa.");
        var target = await db.Users.SingleOrDefaultAsync(x => x.Id == user, ct)
            ?? throw new NotFoundException("Conta não encontrada.");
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
