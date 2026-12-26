using Newtonsoft.Json;

namespace CineCatalog_API.Infrastructure.ExternalServices.Tmdb.Contracts;

public class TmdbVideo
{
    [JsonProperty("key")]
    public string Key { get; set; } = string.Empty;

    [JsonProperty("type")]
    public string Type { get; set; } = string.Empty;

    [JsonProperty("site")]
    public string Site { get; set; } = string.Empty;
}
