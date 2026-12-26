using System.ComponentModel.DataAnnotations;

namespace CineCatalog_API.Contracts.Profiles;

/// <summary>Até quatro favoritos, na ordem em que devem aparecer no perfil.</summary>
public sealed record SetProfileHighlightsRequest([Required, MaxLength(4)] Guid[] MovieIds);
