using CineCatalog_API.Application.DTOs.Administration;
using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CineCatalog_API.Infrastructure.Repositories;

// Projeções SQL do painel. Não materializam entidades de conta, credenciais ou dados do denunciante.
public sealed partial class Moderation
{
    private const int PageSize = 12;

    private static string SearchTerm(string? search)
    {
        var term = search?.Trim() ?? string.Empty;
        if (term.Length > 100) throw new BadRequestException("Filtro inválido.");
        return term;
    }

    private static void ValidatePage(int page)
    {
        if (page is < 1 or > 100_000) throw new BadRequestException("Filtro inválido.");
    }

    // Lê um registro extra para indicar se existe próxima página sem executar COUNT(*).
    private static async Task<AdminPage<T>> ReadPageAsync<T>(IQueryable<T> query, int page, CancellationToken ct)
    {
        var items = await query.Skip((page - 1) * PageSize).Take(PageSize + 1).ToListAsync(ct);
        var hasMore = items.Count > PageSize;
        if (hasMore) items.RemoveAt(PageSize);
        return new AdminPage<T>(items, hasMore);
    }

    public async Task<AdminPage<AdminAccount>> AccountsAsync(string? search, string? filter, int page, CancellationToken ct)
    {
        ValidatePage(page);
        var prefix = SearchTerm(search).ToUpperInvariant();
        if (prefix.Length < 2) return AdminPage<AdminAccount>.Empty;

        var users = db.Users.Where(x => x.NameKey.StartsWith(prefix));
        users = filter switch
        {
            "admin" => users.Where(x => x.AccessLevel == AccountLevel.Administrator),
            "suspended" => users.Where(x => !x.IsActive),
            "active" => users.Where(x => x.IsActive),
            _ => users
        };
        var rows = users.OrderBy(x => x.NameKey).ThenBy(x => x.Id)
            .Select(x => new AdminAccount(x.Id, x.Name, x.IsActive, x.CreatedAt, x.AvatarUrl,
                x.AccessLevel == AccountLevel.Administrator ? "Administrador" :
                x.AccessLevel == AccountLevel.Support ? "Suporte" :
                x.AccessLevel == AccountLevel.Moderator ? "Moderador" : "Membro",
                x.AccessLevel == AccountLevel.Administrator));
        return await ReadPageAsync(rows, page, ct);
    }

    public async Task<AdminPage<AdminMovie>> MoviesAsync(string? search, int page, CancellationToken ct)
    {
        ValidatePage(page);
        var title = SearchTerm(search);
        if (title.Length < 2) return AdminPage<AdminMovie>.Empty;

        var rows = db.Movies.Where(x => x.Title.StartsWith(title))
            .OrderBy(x => x.Title).ThenBy(x => x.Id)
            .Select(x => new AdminMovie(x.Id, x.Title, x.Synopsis, x.CreatedAt, x.ImageUrl, x.Director));
        return await ReadPageAsync(rows, page, ct);
    }

    public async Task<AdminPage<CommentAuthor>> AuthorsAsync(string? search, int page, CancellationToken ct)
    {
        ValidatePage(page);
        var prefix = SearchTerm(search).ToUpperInvariant();
        if (prefix.Length < 2) throw new BadRequestException("Informe ao menos dois caracteres do nome.");

        var rows = db.Users.Where(x => x.NameKey.StartsWith(prefix))
            .OrderBy(x => x.NameKey).ThenBy(x => x.Id)
            .Select(x => new CommentAuthor(x.Id, x.Name, x.AvatarUrl));
        return await ReadPageAsync(rows, page, ct);
    }

    public async Task<AdminPage<AdminComment>> CommentsAsync(Guid? userId, int page, CancellationToken ct)
    {
        ValidatePage(page);
        // Sem a escolha explícita de um autor não há consulta global aos comentários.
        if (userId is null) return AdminPage<AdminComment>.Empty;

        var rows = db.Reviews.Where(x => x.UserId == userId && x.Comment != "")
            .OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id)
            .Select(x => new AdminComment(x.Id, x.Movie.Title + " · " + x.User.Name, x.Comment,
                x.CreatedAt, x.Movie.ImageUrl, x.HasSpoiler ? "Spoiler" : null, x.MovieId));
        return await ReadPageAsync(rows, page, ct);
    }

    public async Task<AdminPage<AdminReport>> ReportsAsync(string? search, string? filter, int page, CancellationToken ct)
    {
        ValidatePage(page);
        var title = SearchTerm(search);
        if (filter is not ("pending" or "closed")) return AdminPage<AdminReport>.Empty;

        var reports = Reports.Where(x => x.Resolved == (filter == "closed"));
        if (title.Length > 0)
        {
            var prefix = title.ToUpperInvariant();
            reports = reports.Where(x => x.Review.Movie.Title.StartsWith(title) || x.Review.User.NameKey.StartsWith(prefix));
        }

        var rows = reports.OrderBy(x => x.CreatedAt).ThenBy(x => x.Id)
            .Select(x => new AdminReport(x.Id, x.Review.Movie.Title + " · " + x.Review.User.Name,
                x.Review.Comment, !x.Resolved, x.ReviewId, x.Reason, x.CreatedAt, x.Review.Movie.ImageUrl, x.Review.MovieId));
        return await ReadPageAsync(rows, page, ct);
    }

    public async Task<AdminPage<AdminAuditEntry>> AuditAsync(string? search, Guid? accountId, int page, CancellationToken ct)
    {
        ValidatePage(page);
        var term = SearchTerm(search);
        if (accountId is null && term.Length < 2) return AdminPage<AdminAuditEntry>.Empty;

        // O histórico da conta inclui ações executadas por ela ou dirigidas a ela.
        var prefix = term.ToUpperInvariant();
        Guid? targetId = Guid.TryParse(term, out var id) ? id : null;
        var rows = from entry in db.Set<AdminEvent>()
                   where accountId == null || entry.TargetId == accountId || entry.ActorId == accountId
                   join actor in db.Users on entry.ActorId equals actor.Id into authors
                   from author in authors.DefaultIfEmpty()
                   where accountId != null || entry.Operation.StartsWith(term) ||
                       author.NameKey.StartsWith(prefix) || entry.TargetId == targetId
                   orderby entry.CreatedAt descending, entry.Id
                   select new AdminAuditEntry(entry.Id, entry.Operation, entry.Reason, entry.CreatedAt,
                       author == null ? "Conta excluída" : author.Name, entry.TargetId);
        return await ReadPageAsync(rows, page, ct);
    }
}
