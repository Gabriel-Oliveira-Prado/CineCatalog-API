using System.ComponentModel.DataAnnotations;

namespace CineCatalog_API.Application.DTOs.Administration;

/// <summary>Somente a sinopse pode ser corrigida por esta operação.</summary>
public sealed record CorrectSynopsisRequest([Required, MaxLength(4000)] string Synopsis);
