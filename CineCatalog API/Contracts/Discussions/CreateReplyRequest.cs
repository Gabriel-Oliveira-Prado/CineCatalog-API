using System.ComponentModel.DataAnnotations;

namespace CineCatalog_API.Contracts.Discussions;

/// <summary>Resposta a uma avaliação. A menção identifica o destinatário, não o autor.</summary>
public sealed record CreateReplyRequest(
    [Required, StringLength(2000)] string Comment,
    bool HasSpoiler,
    Guid? MentionId);
