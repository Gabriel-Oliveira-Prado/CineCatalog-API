using CineCatalog_API.Domain.Exceptions;

namespace CineCatalog_API.Domain.Entities;

// A conversa pertence ao comentário. Uma resposta nunca altera a nota do filme.
public sealed class ReviewReply
{
    private ReviewReply() { }
    public Guid Id { get; private set; }
    public Guid ReviewId { get; private set; }
    public Review Review { get; private set; } = null!;
    public Guid AuthorId { get; private set; }
    public User Author { get; private set; } = null!;
    public Guid? MentionId { get; private set; }
    public User? Mention { get; private set; }
    public string Comment { get; private set; } = "";
    public bool HasSpoiler { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public static ReviewReply Create(Guid review, Guid author, string comment, Guid? mention, bool spoiler, DateTime now)
    {
        if (review == Guid.Empty || author == Guid.Empty || now.Kind != DateTimeKind.Utc)
            throw new DomainValidationException("Resposta inválida.");
        if (string.IsNullOrWhiteSpace(comment)) throw new DomainValidationException("Escreva uma resposta.");
        if (Review.CommentError(comment) is string error) throw new DomainValidationException(error);
        if (mention == author) throw new DomainValidationException("Marque outra pessoa.");
        return new ReviewReply { Id = Guid.NewGuid(), ReviewId = review, AuthorId = author,
            Comment = comment.Trim(), MentionId = mention, HasSpoiler = spoiler, CreatedAt = now };
    }

    public void ClearMention() => MentionId = null;
}
