using System.ComponentModel.DataAnnotations;

namespace CineCatalog_API.Contracts.Profiles;

/// <summary>Até oito filmes recomendados pelo titular da conta.</summary>
public sealed record SetRecommendationsRequest([Required, MaxLength(8)] Guid[] MovieIds);
