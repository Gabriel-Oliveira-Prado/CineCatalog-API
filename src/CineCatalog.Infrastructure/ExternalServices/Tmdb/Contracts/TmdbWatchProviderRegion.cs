using Newtonsoft.Json;

namespace CineCatalog_API.Infrastructure.ExternalServices.Tmdb.Contracts;

public class TmdbWatchProviderRegion
{
    [JsonProperty("link")]
    public string? Link { get; set; }

    [JsonProperty("flatrate")]
    public List<TmdbWatchProvider> Flatrate { get; set; } = new List<TmdbWatchProvider>();

    [JsonProperty("free")]
    public List<TmdbWatchProvider> Free { get; set; } = new List<TmdbWatchProvider>();

    [JsonProperty("ads")]
    public List<TmdbWatchProvider> Ads { get; set; } = new List<TmdbWatchProvider>();

    [JsonProperty("rent")]
    public List<TmdbWatchProvider> Rent { get; set; } = new List<TmdbWatchProvider>();

    [JsonProperty("buy")]
    public List<TmdbWatchProvider> Buy { get; set; } = new List<TmdbWatchProvider>();
}
