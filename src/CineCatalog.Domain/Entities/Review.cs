using CineCatalog_API.Domain.Exceptions;
using CineCatalog_API.Domain.ValueObjects;

namespace CineCatalog_API.Domain.Entities;

public sealed class Review
{
    public const int MaxCommentLength = 2000;

    private Review()
    {
    }

    public Guid Id { get; private set; }
    public Guid MovieId { get; private set; }
    public Guid UserId { get; private set; }
    public ReviewScore Rating { get; private set; } = null!;
    public string Comment { get; private set; } = string.Empty;
    public bool HasSpoiler { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    public User User { get; private set; } = null!;
    public Guid? MentionId { get; private set; }
    public User? Mention { get; private set; }

    public void SetMention(Guid? user)
    {
        if (user == UserId) throw new DomainValidationException("Marque outra pessoa.");
        if (user.HasValue && Comment.Length == 0)
            throw new DomainValidationException("Escreva um comentário para marcar alguém.");
        MentionId = user;
    }
    public Movie Movie { get; private set; } = null!;

    internal static Review Create(
        Guid id,
        Guid movieId,
        Guid userId,
        ReviewScore rating,
        string? comment,
        DateTime now, bool hasSpoiler)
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
            HasSpoiler = hasSpoiler && normalizedComment.Length > 0,
            CreatedAt = now
        };
    }

    internal void Edit(Guid actorId, ReviewScore rating, string? comment, DateTime now, bool? hasSpoiler)
    {
        EnsureOwnedBy(actorId);
        EnsureRating(rating);
        EnsureUtc(now);
        var normalizedComment = NormalizeComment(comment);

        Rating = rating;
        Comment = normalizedComment;
        HasSpoiler = (hasSpoiler ?? HasSpoiler) && normalizedComment.Length > 0;
        UpdatedAt = now;
    }

    // A moderação remove apenas o texto. A nota continua na média do filme.
    public void RemoveComment(DateTime now)
    {
        Comment = string.Empty;
        MentionId = null;
        HasSpoiler = false;
        UpdatedAt = now;
    }

    internal void EnsureOwnedBy(Guid actorId)
    {
        if (UserId != actorId)
        {
            throw new ReviewOwnershipException();
        }
    }

    // Uma nota pode existir sem texto. Se houver comentário, só aceitamos
    // texto legível, permitindo tabulações e quebras de linha.
    public static string? CommentError(string? comment)
    {
        if (string.IsNullOrEmpty(comment)) return null;
        if (comment.Length > MaxCommentLength)
            return $"O comentário não pode exceder {MaxCommentLength} caracteres.";
        if (comment.Any(c => char.IsControl(c) && c is not ('\t' or '\r' or '\n')))
            return "O comentário contém caracteres de controle inválidos.";
        if (comment.All(c => char.IsWhiteSpace(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format))
            return "O comentário não pode consistir apenas de espaços em branco.";
        return null;
    }

    private static string NormalizeComment(string? comment)
    {
        if (CommentError(comment) is { } error) throw new DomainValidationException(error);
        return comment?.Trim() ?? string.Empty;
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
