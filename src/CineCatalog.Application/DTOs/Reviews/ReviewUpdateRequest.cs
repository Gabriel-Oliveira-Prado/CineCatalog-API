namespace CineCatalog_API.Application.DTOs;

/// <summary>Edição da própria avaliação. Omitir o indicador de spoiler preserva sua configuração.</summary>
public class ReviewUpdateRequest
{
    public Guid? MentionId { get; set; }
    public bool? HasSpoiler { get; set; }
    public int Rating { get; set; } // F=1, D=2, C=3, B=4, A=5, S=6
    public string Comment { get; set; } = string.Empty;
}
