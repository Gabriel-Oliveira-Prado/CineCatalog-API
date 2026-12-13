using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Mappings;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CineCatalog_API.Infrastructure.Repositories;

// Consultas de leitura não materializam o agregado de escrita com todas as avaliações.
public sealed class FilmPage(CineCatalogDbContext db) : IFilmPage
{
    public async Task<MovieDetailResponse> DetailsAsync(Guid id, CancellationToken ct)
    {
        var movie = await db.Movies.AsNoTracking().Include(x => x.Genres).SingleOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Filme não encontrado.");
        return EntityMapper.ToDetailResponse(movie);
    }

    public async Task<List<ReviewResponse>> ReviewsAsync(Guid id, Guid? viewer, int page, CancellationToken ct)
    {
        if (page is < 1 or > 1000000) throw new BadRequestException("Página inválida.");
        const int size = 4;
        var rows = await db.Reviews.AsNoTracking().Where(r => r.MovieId == id)
            .OrderByDescending(r => r.UserId == viewer).ThenByDescending(r => r.CreatedAt).ThenBy(r => r.Id)
            .Skip((page - 1) * size).Take(size)
            .Select(r => new { r.Id, r.MovieId, r.UserId, r.User.Name, r.User.AvatarUrl, r.Rating, r.Comment,
                r.HasSpoiler, r.CreatedAt, r.UpdatedAt }).ToListAsync(ct);
        return rows.Select(r => new ReviewResponse { Id = r.Id, MovieId = r.MovieId, UserId = r.UserId,
            UserName = r.Name, UserAvatarUrl = r.AvatarUrl, Rating = r.Rating.Value, Comment = r.Comment,
            HasSpoiler = r.HasSpoiler, CreatedAt = r.CreatedAt, UpdatedAt = r.UpdatedAt }).ToList();
    }
}
