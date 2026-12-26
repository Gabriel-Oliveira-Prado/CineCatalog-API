using Newtonsoft.Json;

namespace CineCatalog_API.Infrastructure.ExternalServices.Tmdb.Contracts;

public class TmdbWatchProvider
{
    [JsonProperty("provider_id")]
    public int ProviderId { get; set; }

    [JsonProperty("provider_name")]
    public string ProviderName { get; set; } = string.Empty;

    [JsonProperty("logo_path")]
    public string? LogoPath { get; set; }
}
