using System.ComponentModel.DataAnnotations;

namespace CineCatalog_API.Contracts.Playlists;

/// <summary>Nome da nova cópia privada. A playlist de origem precisa estar pública.</summary>
public sealed record CopyPlaylistRequest([Required, StringLength(80)] string Name);
