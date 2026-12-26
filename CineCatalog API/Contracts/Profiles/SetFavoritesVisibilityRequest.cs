using System.Text.Json.Serialization;

namespace CineCatalog_API.Contracts.Profiles;

/// <summary>Indica se os favoritos da conta podem aparecer no perfil público.</summary>
public sealed record SetFavoritesVisibilityRequest([property: JsonRequired] bool ShareFavorites);
