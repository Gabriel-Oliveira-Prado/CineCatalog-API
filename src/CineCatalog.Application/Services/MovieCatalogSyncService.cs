using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Interfaces;
using CineCatalog_API.Application.Mappings;
using CineCatalog_API.Application.Models;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;
using CineCatalog_API.Domain.Exceptions;
using CineCatalog_API.Domain.ValueObjects;

namespace CineCatalog_API.Application.Services;

/// <summary>
/// Application use case for enriching the local catalog. The external provider is accessed
/// through a provider-neutral port; TMDb translation belongs to Infrastructure.
/// </summary>
public sealed class MovieCatalogSyncService : IMovieCatalogSyncService
{
    private readonly IMovieRepository _movieRepository;
    private readonly IGenreRepository _genreRepository;
    private readonly IExternalMovieCatalog _externalCatalog;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly CatalogSyncPolicy _policy;

    public MovieCatalogSyncService(
        IMovieRepository movieRepository,
        IGenreRepository genreRepository,
        IExternalMovieCatalog externalCatalog,
        IUnitOfWork unitOfWork,
        IClock clock,
        CatalogSyncPolicy policy)
    {
        _movieRepository = movieRepository;
        _genreRepository = genreRepository;
        _externalCatalog = externalCatalog;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _policy = policy;
    }

    public async Task<List<MovieResponse>> SearchWithFallbackAsync(string searchTerm)
    {
        if (string.IsNullOrWhiteSpace(searchTerm))
        {
            return new List<MovieResponse>();
        }

        var (localMovies, totalCount) = await _movieRepository.GetFilteredAndPaginatedAsync(
            searchTerm, null, null, null, null, null, 1, 50, "Title", false);

        if (totalCount >= _policy.MinimumLocalResults)
        {
            return localMovies.Select(EntityMapper.ToResponse).ToList();
        }

        var references = (await _externalCatalog.SearchAsync(searchTerm))
            .Take(_policy.MaximumSearchImports)
            .ToList();
        var importedMovies = await ImportMoviesAsync(references);
        var mergedMovies = localMovies.ToList();

        foreach (var movie in importedMovies.Where(movie => mergedMovies.All(local => local.Id != movie.Id)))
        {
            mergedMovies.Add(movie);
        }

        return mergedMovies.Select(EntityMapper.ToResponse).ToList();
    }

    public async Task<List<MovieResponse>> GetTrendingMoviesAsync()
    {
        var references = (await _externalCatalog.GetTrendingAsync())
            .Take(_policy.MaximumTrendingImports)
            .ToList();
        return (await ImportMoviesAsync(references)).Select(EntityMapper.ToResponse).ToList();
    }

    public async Task<StreamingAvailabilityResponse> GetStreamingAvailabilityAsync(Guid movieId)
    {
        var movie = await _movieRepository.GetByIdAsync(movieId)
            ?? throw new NotFoundException("Filme não encontrado.");
        var storedCatalog = movie.StreamingCatalog;

        if (!movie.ExternalCatalogId.HasValue)
        {
            return CreateAvailabilityResponse(_policy.DefaultWatchRegion, storedCatalog, movie.Title, link: null, source: "Catálogo local");
        }

        var external = await _externalCatalog.GetStreamingAvailabilityAsync(
            movie.ExternalCatalogId.Value,
            movie.Title);

        if (external is null)
        {
            if (storedCatalog.Offers.Count == 0)
                throw new ExternalCatalogUnavailableException("Não foi possível verificar as plataformas agora.");
            return CreateAvailabilityResponse(_policy.DefaultWatchRegion, storedCatalog, movie.Title, link: null, source: "Último registro do catálogo");
        }

        var externalCatalog = StreamingCatalog.Create(external.Offers.Select(offer => StreamingOffer.Create(
            offer.ProviderId,
            offer.Name,
            offer.Availability,
            offer.Link,
            offer.LogoPath)));

        var catalog = externalCatalog.Offers.Count == 0 && storedCatalog.Offers.Count > 0
            ? storedCatalog
            : externalCatalog;

        if (ReferenceEquals(catalog, externalCatalog))
        {
            movie.ReplaceStreamingCatalog(catalog, _clock.UtcNow);
            await _unitOfWork.SaveChangesAsync();
        }

        return CreateAvailabilityResponse(external.Region, catalog, movie.Title, external.Link,
            ReferenceEquals(catalog, storedCatalog) ? "Último registro do catálogo" : "JustWatch via TMDB");
    }

    private async Task<List<Movie>> ImportMoviesAsync(IReadOnlyList<ExternalMovieReference> references)
    {
        var importedMovies = new List<Movie>();
        var missingReferences = new List<ExternalMovieReference>();

        foreach (var reference in references)
        {
            var existingMovie = await _movieRepository.GetByExternalCatalogIdAsync(reference.Id)
                ?? await _movieRepository.GetByTitleAsync(reference.Title);

            if (existingMovie is null)
            {
                missingReferences.Add(reference);
                continue;
            }

            if (!existingMovie.ExternalCatalogId.HasValue)
            {
                existingMovie.AssociateExternalCatalog(reference.Id, reference.PosterUrl, _clock.UtcNow);
                await _unitOfWork.SaveChangesAsync();
            }

            importedMovies.Add(existingMovie);
        }

        var details = await Task.WhenAll(missingReferences.Select(async reference =>
        {
            try
            {
                return await _externalCatalog.GetDetailsAsync(reference.Id);
            }
            catch (Exception)
            {
                return null;
            }
        }));

        var genreCache = new Dictionary<string, Genre>(StringComparer.OrdinalIgnoreCase);
        foreach (var detail in details.Where(detail => detail is not null).Cast<ExternalMovieDetails>())
        {
            var prepared = await PrepareExternalMovieAsync(detail, genreCache);
            if (prepared is null)
            {
                continue;
            }

            foreach (var genre in prepared.NewGenres)
            {
                await _genreRepository.AddAsync(genre);
            }

            await _movieRepository.AddAsync(prepared.Movie);
            await _unitOfWork.SaveChangesAsync();

            foreach (var genre in prepared.Genres)
            {
                genreCache[genre.Name] = genre;
            }

            importedMovies.Add(prepared.Movie);
        }

        return importedMovies;
    }

    private async Task<PreparedExternalMovie?> PrepareExternalMovieAsync(
        ExternalMovieDetails detail,
        IReadOnlyDictionary<string, Genre> genreCache)
    {
        MovieMetadata metadata;
        List<Genre> genreCandidates;
        try
        {
            metadata = MovieMetadata.ForExternal(
                detail.Title,
                detail.Description,
                detail.Synopsis,
                detail.Director,
                detail.Cast,
                detail.ReleaseYear,
                detail.DurationMinutes,
                detail.Certification,
                detail.PosterUrl,
                detail.BackdropUrl,
                detail.TrailerUrl);

            genreCandidates = (detail.Genres ?? Array.Empty<string>())
                .Select(name => name?.Trim() ?? string.Empty)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(name => Genre.Create(Guid.NewGuid(), name))
                .ToList();
        }
        catch (DomainException)
        {
            return null;
        }

        var genres = new List<Genre>(genreCandidates.Count);
        var newGenres = new List<Genre>();
        foreach (var candidate in genreCandidates)
        {
            if (genreCache.TryGetValue(candidate.Name, out var cachedGenre))
            {
                genres.Add(cachedGenre);
                continue;
            }

            var persistedGenre = await _genreRepository.GetByNameAsync(candidate.Name);
            if (persistedGenre is not null)
            {
                genres.Add(persistedGenre);
                continue;
            }

            genres.Add(candidate);
            newGenres.Add(candidate);
        }

        try
        {
            var movie = Movie.ImportFromExternal(
                Guid.NewGuid(),
                detail.Id,
                metadata,
                genres,
                _clock.UtcNow);
            return new PreparedExternalMovie(movie, genres, newGenres);
        }
        catch (DomainException)
        {
            return null;
        }
    }

    private sealed record PreparedExternalMovie(
        Movie Movie,
        IReadOnlyList<Genre> Genres,
        IReadOnlyList<Genre> NewGenres);

    private static StreamingAvailabilityResponse CreateAvailabilityResponse(
        string region,
        StreamingCatalog catalog,
        string movieTitle,
        string? link,
        string source = "JustWatch via TMDB")
    {
        link ??= catalog.Offers.Select(offer => offer.Link).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
        if (string.IsNullOrWhiteSpace(link) || link.Contains("justwatch.com", StringComparison.OrdinalIgnoreCase))
        {
            link = $"https://www.google.com/search?q=onde+assistir+{Uri.EscapeDataString(movieTitle)}";
        }

        return new StreamingAvailabilityResponse
        {
            Region = string.IsNullOrWhiteSpace(region) ? "BR" : region.ToUpperInvariant(),
            Link = link,
            Platforms = StreamingPlatformsJson.ToResponse(catalog),
            Source = source
        };
    }
}
