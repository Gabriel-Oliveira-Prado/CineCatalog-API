using System.Collections.Generic;
using Newtonsoft.Json;

namespace CineCatalog_API.Infrastructure.ExternalServices.Tmdb.Contracts
{
    public class TmdbWatchProvidersResponse
    {
        [JsonProperty("results")]
        public Dictionary<string, TmdbWatchProviderRegion> Results { get; set; } = new Dictionary<string, TmdbWatchProviderRegion>();
    }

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

    public class TmdbWatchProvider
    {
        [JsonProperty("provider_id")]
        public int ProviderId { get; set; }

        [JsonProperty("provider_name")]
        public string ProviderName { get; set; } = string.Empty;

        [JsonProperty("logo_path")]
        public string? LogoPath { get; set; }
    }
}
