namespace CineCatalog_API.Application.DTOs;

/// <summary>Registro da avaliação no histórico privado do autor.</summary>
public sealed record ReviewActivity(Guid MovieId, string MovieTitle, int Rating, string Comment, DateTime ActivityAt, bool HasSpoiler);
