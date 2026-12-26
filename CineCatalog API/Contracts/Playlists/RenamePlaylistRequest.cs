using System.ComponentModel.DataAnnotations;

namespace CineCatalog_API.Contracts.Playlists;

/// <summary>Novo nome da playlist identificada pela rota.</summary>
public sealed record RenamePlaylistRequest([Required, StringLength(80)] string Name);
