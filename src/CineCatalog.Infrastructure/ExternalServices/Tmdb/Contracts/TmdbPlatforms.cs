using Newtonsoft.Json;

namespace CineCatalog_API.Infrastructure.ExternalServices.Tmdb.Contracts;

public class TmdbPlatforms
{
    [JsonProperty("results")] public List<TmdbWatchProvider> Results { get; set; } = new();
}
