using CineCatalog_API.Domain.Exceptions;
using CineCatalog_API.Domain.ValueObjects;

namespace CineCatalog_API.Domain.Entities;

public sealed class Review
{
    private Review()
    {
    }

    public Guid Id { get; private set; }
    public Guid MovieId { get; private set; }
    public Guid UserId { get; private set; }
    public ReviewScore Rating { get; private set; } = null!;
    public string Comment { get; private set; } = string.Empty;
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    public User User { get; private set; } = null!;
    public Movie Movie { get; private set; } = null!;

    internal static Review Create(
        Guid id,
        Guid movieId,
        Guid userId,
        ReviewScore rating,
        string? comment,
        DateTime now)
    {
        if (id == Guid.Empty || movieId == Guid.Empty || userId == Guid.Empty)
        {
            throw new DomainValidationException("Avaliação, filme e usuário devem possuir identificadores válidos.");
        }

        EnsureRating(rating);
        EnsureUtc(now);
        var normalizedComment = NormalizeComment(comment);

        return new Review
        {
            Id = id,
            MovieId = movieId,
            UserId = userId,
            Rating = rating,
            Comment = normalizedComment,
            CreatedAt = now
        };
    }

    internal void Edit(Guid actorId, ReviewScore rating, string? comment, DateTime now)
    {
        EnsureOwnedBy(actorId);
        EnsureRating(rating);
        EnsureUtc(now);
        var normalizedComment = NormalizeComment(comment);

        Rating = rating;
        Comment = normalizedComment;
        UpdatedAt = now;
    }

    internal void EnsureOwnedBy(Guid actorId)
    {
        if (UserId != actorId)
        {
            throw new ReviewOwnershipException();
        }
    }

    private static string NormalizeComment(string? comment)
    {
        if (comment is null || comment.Length == 0)
        {
            return string.Empty;
        }

        if (string.IsNullOrWhiteSpace(comment))
        {
            throw new DomainValidationException("O comentário não pode consistir apenas de espaços em branco.");
        }

        var normalized = comment.Trim();
        if (normalized.Length > 2000)
        {
            throw new DomainValidationException("O comentário não pode exceder 2000 caracteres.");
        }

        return normalized;
    }

    private static void EnsureRating(ReviewScore? rating)
    {
        if (rating is null)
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
