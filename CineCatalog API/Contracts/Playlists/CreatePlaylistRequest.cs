using System.ComponentModel.DataAnnotations;

namespace CineCatalog_API.Contracts.Playlists;

/// <summary>Nome da playlist e, opcionalmente, primeiro filme. A conta vem da sessão.</summary>
public sealed record CreatePlaylistRequest(
    [Required, StringLength(80)] string Name,
    Guid? MovieId = null);
