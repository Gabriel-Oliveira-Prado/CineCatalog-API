using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Ports;

namespace CineCatalog_API.Application.Services;

/// <summary>Obtém elenco e direção juntos. Um filme sem referência externa ainda pode ter elenco local.</summary>
public sealed class MovieCreditsService(IMovieRepository movies, IExternalMovieCatalog catalog, ICatalogCache cache)
{
    public async Task<FilmCredits> ReadAsync(Guid id, CancellationToken ct)
    {
        var movie = await movies.GetByIdAsync(id) ?? throw new NotFoundException("Filme não encontrado.");
        FilmCredits? credits = null;
        if (movie.ExternalCatalogId is int external)
        {
            try
            {
                credits = await cache.ReadAsync(("credits", external), TimeSpan.FromHours(6),
                    () => catalog.GetFilmCreditsAsync(external), ct, local: false);
            }
            catch (ExternalCatalogUnavailableException)
            {
                // Não guarda uma indisponibilidade temporária como se fossem créditos definitivos.
            }
        }

        if (credits?.Cast.Count > 0) return credits;
        var cast = movie.Cast.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(name => new CastCredit(name, null, null)).ToArray();
        return new(cast, credits?.Directors ?? []);
    }
}
