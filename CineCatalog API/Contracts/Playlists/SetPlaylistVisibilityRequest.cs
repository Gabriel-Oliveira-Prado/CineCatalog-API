using System.Text.Json.Serialization;

namespace CineCatalog_API.Contracts.Playlists;

/// <summary>A visibilidade é obrigatória para não confundir um campo ausente com uma escolha privada.</summary>
public sealed record SetPlaylistVisibilityRequest([property: JsonRequired] bool IsPublic);
