using Newtonsoft.Json;

namespace CineCatalog_API.Infrastructure.ExternalServices.Tmdb.Contracts;

public class TmdbWatchProvidersResponse
{
    [JsonProperty("results")]
    public Dictionary<string, TmdbWatchProviderRegion> Results { get; set; } = new Dictionary<string, TmdbWatchProviderRegion>();
}
