using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.Mappings;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CineCatalog_API.Infrastructure.Catalog;

public sealed class PopularMovie
{
    public Guid MovieId { get; set; }
    public Movie Movie { get; set; } = null!;
    public int Position { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class PopularConfiguration : IEntityTypeConfiguration<PopularMovie>
{
    public void Configure(EntityTypeBuilder<PopularMovie> builder)
    {
        builder.ToTable("PopularMovies");
        builder.HasKey(x => x.MovieId);
        builder.HasOne(x => x.Movie).WithMany().HasForeignKey(x => x.MovieId).OnDelete(DeleteBehavior.Cascade);
    }
}

// O ranking persiste entre reinicializações. A ficha e as notas continuam vindo do catálogo atual.
public sealed class PopularCatalog(CineCatalogDbContext db) : IPopularCatalog
{
    public async Task<List<MovieResponse>> ReadAsync(CancellationToken ct)
    {
        var ranked = await db.Set<PopularMovie>().AsNoTracking()
            .Include(row => row.Movie).ThenInclude(movie => movie.Genres)
            .OrderBy(row => row.Position).ToListAsync(ct);
        var movies = ranked.Select(row => row.Movie).ToList();
        if (movies.Count == 0)
            movies = await db.Movies.AsNoTracking().Include(x => x.Genres)
                .OrderByDescending(x => x.ReviewsCount).ThenByDescending(x => x.CreatedAt)
                .ThenBy(x => x.Id).Take(12).ToListAsync(ct);
        return movies.Select(EntityMapper.ToResponse).ToList();
    }

    public async Task PublishAsync(IReadOnlyList<Guid> ids, DateTime updatedAt, CancellationToken ct)
    {
        if (ids.Count == 0) return;
        var rows = db.Set<PopularMovie>();
        var current = await rows.ToDictionaryAsync(x => x.MovieId, ct);
        // Se uma importação individual falhar, preenche a fileira com o ranking anterior.
        var next = ids.Concat(current.Values.OrderBy(x => x.Position).Select(x => x.MovieId))
            .Distinct().Take(12).ToArray();
        rows.RemoveRange(current.Values.Where(row => !next.Contains(row.MovieId)));
        for (var i = 0; i < next.Length; i++)
        {
            if (!current.TryGetValue(next[i], out var row))
                row = rows.Add(new PopularMovie { MovieId = next[i] }).Entity;
            row.Position = i;
            row.UpdatedAt = updatedAt;
        }
        await db.SaveChangesAsync(ct);
    }
}
