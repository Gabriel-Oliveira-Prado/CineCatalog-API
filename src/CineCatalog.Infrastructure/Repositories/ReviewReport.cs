using CineCatalog_API.Domain.Entities;

namespace CineCatalog_API.Infrastructure.Repositories;

// Registro persistido da denúncia. O identificador do denunciante não é enviado ao painel.
public sealed class ReviewReport
{
    public Guid Id { get; set; }
    public Guid ReviewId { get; set; }
    public Review Review { get; set; } = null!;
    public Guid ReporterId { get; set; }
    public string Reason { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public bool Resolved { get; set; }
}
