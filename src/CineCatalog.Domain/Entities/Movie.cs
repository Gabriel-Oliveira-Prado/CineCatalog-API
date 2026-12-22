using System.Collections.ObjectModel;
using CineCatalog_API.Domain.Exceptions;
using CineCatalog_API.Domain.ValueObjects;

namespace CineCatalog_API.Domain.Entities;

/// <summary>
/// Aggregate root for the movie catalog. Reviews can only be changed through this type,
/// keeping the persisted rating summary consistent with the review collection.
/// </summary>
public sealed class Movie
{
    private readonly List<Genre> _genres = new();
    private readonly List<Review> _reviews = new();
    private readonly List<Favorite> _favorites = new();
    private readonly ReadOnlyCollection<Genre> _genresView;
    private readonly ReadOnlyCollection<Review> _reviewsView;
    private readonly ReadOnlyCollection<Favorite> _favoritesView;

    private Movie()
    {
        _genresView = _genres.AsReadOnly();
        _reviewsView = _reviews.AsReadOnly();
        _favoritesView = _favorites.AsReadOnly();
    }

    public Guid Id { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public string Synopsis { get; private set; } = string.Empty;
    public string Director { get; private set; } = string.Empty;
    public string Cast { get; private set; } = string.Empty;
    public int ReleaseYear { get; private set; }
    public int DurationMinutes { get; private set; }
    public string Rating { get; private set; } = string.Empty;
    public double AverageRating { get; private set; }
    public int ReviewsCount { get; private set; }
    public long RatingTotal { get; private set; }
    public double Popularity { get; private set; }

    public void UpdatePopularity(double value)
    {
        if (ExternalCatalogId.HasValue && double.IsFinite(value) && value >= 0)
            Popularity = value;
    }
    public string ImageUrl { get; private set; } = string.Empty;
    public string? BackdropUrl { get; private set; }
    public string TrailerUrl { get; private set; } = string.Empty;
    public StreamingCatalog StreamingCatalog { get; private set; } = StreamingCatalog.Empty;
    public int? ExternalCatalogId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public IReadOnlyCollection<Genre> Genres => _genresView;
    public IReadOnlyCollection<Review> Reviews => _reviewsView;
    public IReadOnlyCollection<Favorite> Favorites => _favoritesView;

    public static Movie CreateManual(
        Guid id,
        MovieMetadata metadata,
        IEnumerable<Genre> genres,
        StreamingCatalog streamingCatalog,
        DateTime now)
    {
        if (id == Guid.Empty)
        {
            throw new DomainValidationException("O identificador do filme é obrigatório.");
        }

        EnsureUtc(now);
        var normalizedGenres = NormalizeGenres(genres, requireAtLeastOne: true);
        var movie = Create(id, metadata, streamingCatalog, now);
        movie.SetGenres(normalizedGenres);
        return movie;
    }

    public static Movie ImportFromExternal(
        Guid id,
        int externalCatalogId,
        MovieMetadata metadata,
        IEnumerable<Genre> genres,
        DateTime now)
    {
        if (externalCatalogId <= 0)
        {
            throw new DomainValidationException("O identificador do catálogo externo deve ser positivo.");
        }

        EnsureUtc(now);
        var normalizedGenres = NormalizeGenres(genres, requireAtLeastOne: false);
        var movie = Create(id, metadata, StreamingCatalog.Empty, now);
        movie.ExternalCatalogId = externalCatalogId;
        movie.SetGenres(normalizedGenres);
        return movie;
    }

    public void CorrectSynopsis(string synopsis, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(synopsis) || synopsis.Length > 4000)
            throw new DomainValidationException("Informe a sinopse com até 4.000 caracteres.");
        Synopsis = synopsis.Trim();
        Description = Synopsis.Length > 200 ? Synopsis[..197] + "..." : Synopsis;
        UpdatedAt = now;
    }

    public void UpdateDetails(
        MovieMetadata metadata,
        IEnumerable<Genre> genres,
        StreamingCatalog streamingCatalog,
        DateTime now)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        EnsureUtc(now);
        var normalizedGenres = NormalizeGenres(genres, requireAtLeastOne: true);
        var normalizedStreamingCatalog = streamingCatalog ?? StreamingCatalog.Empty;

        Apply(metadata);
        StreamingCatalog = normalizedStreamingCatalog;
        SetGenres(normalizedGenres);
        UpdatedAt = now;
    }

    public void AssociateExternalCatalog(int externalCatalogId, string? posterUrl, DateTime now)
    {
        EnsureUtc(now);
        if (externalCatalogId <= 0)
        {
            throw new DomainValidationException("O identificador do catálogo externo deve ser positivo.");
        }

        ExternalCatalogId = externalCatalogId;
        if (ShouldReplacePoster(posterUrl))
        {
            ImageUrl = posterUrl!.Trim();
        }

        UpdatedAt = now;
    }

    public void ReplaceStreamingCatalog(StreamingCatalog catalog, DateTime now)
    {
        EnsureUtc(now);
        StreamingCatalog = catalog ?? StreamingCatalog.Empty;
        UpdatedAt = now;
    }

    public Review AddReview(Guid reviewId, Guid userId, ReviewScore score, string? comment, DateTime now, bool hasSpoiler = false)
    {
        EnsureUtc(now);
        EnsureReviewScore(score);
        if (_reviews.Any(review => review.UserId == userId))
        {
            throw new DuplicateReviewException();
        }

        var review = Review.Create(reviewId, Id, userId, score, comment, now, hasSpoiler);
        _reviews.Add(review);
        AdjustRating(1, score.Value);
        UpdatedAt = now;
        return review;
    }

    public Review EditReview(Guid reviewId, Guid actorId, ReviewScore score, string? comment, DateTime now, bool? hasSpoiler = null)
    {
        EnsureUtc(now);
        EnsureReviewScore(score);
        var review = FindReview(reviewId);
        var previous = review.Rating.Value;
        review.Edit(actorId, score, comment, now, hasSpoiler);
        AdjustRating(0, score.Value - previous);
        UpdatedAt = now;
        return review;
    }

    public void RemoveReview(Guid reviewId, Guid actorId, DateTime now)
    {
        EnsureUtc(now);
        var review = FindReview(reviewId);
        review.EnsureOwnedBy(actorId);
        _reviews.Remove(review);
        AdjustRating(-1, -review.Rating.Value);
        UpdatedAt = now;
    }

    private static Movie Create(Guid id, MovieMetadata metadata, StreamingCatalog streamingCatalog, DateTime now)
    {
        if (id == Guid.Empty)
        {
            throw new DomainValidationException("O identificador do filme é obrigatório.");
        }

        ArgumentNullException.ThrowIfNull(metadata);
        EnsureUtc(now);

        var movie = new Movie
        {
            Id = id,
            CreatedAt = now,
            UpdatedAt = now,
            StreamingCatalog = streamingCatalog ?? StreamingCatalog.Empty
        };
        movie.Apply(metadata);
        return movie;
    }

    private void Apply(MovieMetadata metadata)
    {
        Title = metadata.Title;
        Description = metadata.Description;
        Synopsis = metadata.Synopsis;
        Director = metadata.Director;
        Cast = metadata.Cast;
        ReleaseYear = metadata.ReleaseYear;
        DurationMinutes = metadata.DurationMinutes;
        Rating = metadata.Rating;
        ImageUrl = metadata.ImageUrl;
        BackdropUrl = metadata.BackdropUrl;
        TrailerUrl = metadata.TrailerUrl;
    }

    private static IReadOnlyList<Genre> NormalizeGenres(IEnumerable<Genre>? genres, bool requireAtLeastOne)
    {
        var distinctGenres = (genres ?? Array.Empty<Genre>())
            .Where(genre => genre is not null)
            .DistinctBy(genre => genre.Id)
            .ToList();

        if (requireAtLeastOne && distinctGenres.Count == 0)
        {
            throw new DomainValidationException("O filme deve conter pelo menos um gênero cadastrado.");
        }

        return distinctGenres;
    }

    private void SetGenres(IEnumerable<Genre> genres)
    {
        _genres.Clear();
        _genres.AddRange(genres);
    }

    private Review FindReview(Guid reviewId)
    {
        return _reviews.SingleOrDefault(review => review.Id == reviewId)
            ?? throw new ReviewNotFoundDomainException();
    }

    // Mantém a soma exata: o agregado pode carregar só a avaliação em edição.
    private void AdjustRating(int countDelta, int scoreDelta)
    {
        ReviewsCount += countDelta;
        RatingTotal += scoreDelta;
        AverageRating = ReviewsCount == 0 ? 0 : Math.Round((double)RatingTotal / ReviewsCount, 2);
    }

    private bool ShouldReplacePoster(string? posterUrl)
    {
        return !string.IsNullOrWhiteSpace(posterUrl)
            && (string.IsNullOrWhiteSpace(ImageUrl)
                || ImageUrl.Contains("amazon", StringComparison.OrdinalIgnoreCase));
    }

    private static void EnsureReviewScore(ReviewScore? score)
    {
        if (score is null)
        {
            throw new DomainValidationException("A avaliação é obrigatória.");
        }
    }

    private static void EnsureUtc(DateTime value)
    {
        if (value.Kind != DateTimeKind.Utc)
        {
            throw new DomainValidationException("Datas de domínio devem estar em UTC.");
        }
    }
}
