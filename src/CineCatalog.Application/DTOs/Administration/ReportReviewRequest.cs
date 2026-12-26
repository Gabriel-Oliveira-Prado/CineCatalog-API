using System.ComponentModel.DataAnnotations;

namespace CineCatalog_API.Application.DTOs.Administration;

/// <summary>Motivo da denúncia. A avaliação vem da rota, e o denunciante, da sessão.</summary>
public sealed record ReportReviewRequest([Required, MaxLength(32)] string Reason);
