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

    public async Task<int[]> RefreshSearchAsync(string searchTerm)
    {
        var key = MovieSearch.TitleKey(searchTerm);
        if (key.Length == 0) return Array.Empty<int>();

        IReadOnlyList<ExternalMovieReference> results;
        try
        {
            results = await _externalCatalog.SearchAsync(searchTerm);
        }
        catch (ExternalCatalogUnavailableException)
        {
            // Uma falha no provedor não deve impedir a consulta ao catálogo local.
            return Array.Empty<int>();
        }

        // A quantidade já cadastrada não indica se uma franquia está completa.
        var ranked = results.DistinctBy(item => item.Id)
            .Select(item => (Item: item, Score: MovieSearch.Score(item, key)))
            .Where(hit => hit.Score > 0)
            .OrderByDescending(hit => hit.Score)
            .ThenBy(hit => string.IsNullOrEmpty(hit.Item.PosterUrl))
            .Take(_policy.MaximumSearchImports)
            .ToList();
        if (ranked.Count == 0) return Array.Empty<int>();

        var movies = await ImportMoviesAsync(ranked.Select(hit => hit.Item).ToList());
        return ranked.Select(hit => hit.Item.Id)
            .Where(id => movies.Any(movie => movie.ExternalCatalogId == id))
            .ToArray();
    }

    public async Task<Guid> ResolveAsync(int externalId)
    {
        var movies = await ImportMoviesAsync([new ExternalMovieReference(externalId, "", null)]);
        return movies.FirstOrDefault()?.Id ?? throw new NotFoundException("Não foi possível abrir o filme.");
    }

    private static StreamingCatalog ToCatalog(IEnumerable<ExternalStreamingOffer> offers) =>
        StreamingCatalog.Create(offers.Select(o => StreamingOffer.Create(o.ProviderId, o.Name, o.Availability, o.Link, o.LogoPath)));

    public async Task RefreshPlatformAsync(int providerId, int[]? searchIds, CancellationToken ct)
    {
        // Só complementa o acervo quando o filtro é usado. A busca textual já selecionou suas fichas.
        var references = searchIds is null
            ? (await _externalCatalog.DiscoverAsync(providerId, ct)).DistinctBy(r => r.Id).Take(_policy.MaximumSearchImports).ToList()
            : searchIds.Select(id => new ExternalMovieReference(id, "", null)).ToList();
        if (references.Count == 0) return;
        var movies = searchIds is null ? await ImportMoviesAsync(references)
            : await _movieRepository.GetImportCandidatesAsync(references);
        // Fichas anteriores à inclusão de watch/providers podem não ter as ofertas regionais.
        foreach (var batch in movies.Where(m => m.ExternalCatalogId.HasValue && m.StreamingCatalog.Offers.Count == 0).Chunk(5))
        {
            ct.ThrowIfCancellationRequested();
            var results = await Task.WhenAll(batch.Select(m =>
                _externalCatalog.GetStreamingAvailabilityAsync(m.ExternalCatalogId!.Value, m.Title)));
            for (var i = 0; i < batch.Length; i++)
                if (results[i] is { Offers.Count: > 0 } availability)
                    batch[i].ReplaceStreamingCatalog(ToCatalog(availability.Offers), _clock.UtcNow);
        }
        await _unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<List<MovieResponse>> GetTrendingMoviesAsync()
    {
        var references = (await _externalCatalog.GetTrendingAsync())
            .Take(_policy.MaximumTrendingImports)
            .ToList();
        // Uma estreia pode vir à frente de títulos que já estavam no acervo.
        var imported = await ImportMoviesAsync(references);
        var changed = false;
        foreach (var item in references)
        {
            var movie = Match(imported, item);
            if (movie is null || movie.Popularity == item.Popularity) continue;
            movie.UpdatePopularity(item.Popularity);
            changed = true;
        }
        if (changed) await _unitOfWork.SaveChangesAsync();
        return references.Select(item => Match(imported, item)).OfType<Movie>()
            .DistinctBy(movie => movie.Id).Select(EntityMapper.ToResponse).ToList();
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

    private static readonly SemaphoreSlim ImportLock = new(1, 1);

    private static Movie? Match(IReadOnlyList<Movie> movies, ExternalMovieReference reference) =>
        movies.FirstOrDefault(movie => movie.ExternalCatalogId == reference.Id)
        ?? movies.FirstOrDefault(movie => !movie.ExternalCatalogId.HasValue &&
            movie.Title.Equals(reference.Title, StringComparison.OrdinalIgnoreCase));

    private async Task<List<Movie>> ImportMoviesAsync(IReadOnlyList<ExternalMovieReference> references)
    {
        if (references.Count == 0) return new List<Movie>();
        var candidates = await _movieRepository.GetImportCandidatesAsync(references);
        var missing = references.Where(item => Match(candidates, item) is null).ToList();
        if (missing.Count == 0 && candidates.All(movie => movie.ExternalCatalogId.HasValue))
            return references.Select(item => Match(candidates, item)!).ToList();

        var details = await Task.WhenAll(missing.Select(async reference =>
        {
            try
            {
                return await _externalCatalog.GetDetailsAsync(reference.Id);
            }
            catch (ExternalCatalogUnavailableException)
            {
                return null;
            }
        }));

        // Pesquisas consecutivas podem descobrir o mesmo filme. Não bloquear o acesso à rede.
        await ImportLock.WaitAsync();
        try
        {
            return await SaveImportsAsync(references, details.OfType<ExternalMovieDetails>());
        }
        finally
        {
            ImportLock.Release();
        }
    }

    private async Task<List<Movie>> SaveImportsAsync(
        IReadOnlyList<ExternalMovieReference> references, IEnumerable<ExternalMovieDetails> details)
    {
        var candidates = await _movieRepository.GetImportCandidatesAsync(references);
        var importedMovies = new List<Movie>();
        foreach (var reference in references)
        {
            var existingMovie = Match(candidates, reference);
            if (existingMovie is null) continue;
            if (!existingMovie.ExternalCatalogId.HasValue)
            {
                existingMovie.AssociateExternalCatalog(reference.Id, reference.PosterUrl, _clock.UtcNow);
                await _unitOfWork.SaveChangesAsync();
            }
            importedMovies.Add(existingMovie);
        }

        var genreCache = new Dictionary<string, Genre>(StringComparer.OrdinalIgnoreCase);
        foreach (var detail in details)
        {
            if (importedMovies.Any(movie => movie.ExternalCatalogId == detail.Id)) continue;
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
            movie.UpdatePopularity(detail.Popularity);
            if (detail.Offers is { Count: > 0 })
                movie.ReplaceStreamingCatalog(ToCatalog(detail.Offers), _clock.UtcNow);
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
