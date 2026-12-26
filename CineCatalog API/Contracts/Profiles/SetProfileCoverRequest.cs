using System.Text.Json.Serialization;

namespace CineCatalog_API.Contracts.Profiles;

/// <summary>Imagem RGB de 768 por 192 pixels. Enviar o campo com valor nulo remove a capa.</summary>
public sealed record SetProfileCoverRequest([property: JsonRequired] byte[]? Pixels);
