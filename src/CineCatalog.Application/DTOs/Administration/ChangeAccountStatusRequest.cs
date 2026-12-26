using System.ComponentModel.DataAnnotations;

namespace CineCatalog_API.Application.DTOs.Administration;

/// <summary>A suspensão exige uma justificativa para o histórico administrativo.</summary>
public sealed record ChangeAccountStatusRequest([Required] bool? Active, [MaxLength(180)] string? Reason);
