using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace CineCatalog_API.Contracts.Playlists;

/// <summary>Ordem completa dos filmes e versão lida pelo cliente para detectar alterações simultâneas.</summary>
public sealed record ReorderPlaylistRequest(
    [Required] Guid[] MovieIds,
    [property: JsonRequired] long OrderVersion);
