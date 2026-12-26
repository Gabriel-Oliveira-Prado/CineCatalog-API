using Newtonsoft.Json;

namespace CineCatalog_API.Infrastructure.ExternalServices.Tmdb.Contracts;

public class TmdbCastMember
{
    [JsonProperty("character")] public string? Character { get; set; }
    [JsonProperty("profile_path")] public string? ProfilePath { get; set; }
    [JsonProperty("name")]
    public string Name { get; set; } = string.Empty;
}
