using Newtonsoft.Json;

namespace CineCatalog_API.Infrastructure.ExternalServices.Tmdb.Contracts;

public class TmdbReleaseDatesResult
{
    [JsonProperty("iso_3166_1")]
    public string Iso3166 { get; set; } = string.Empty;

    [JsonProperty("release_dates")]
    public List<TmdbReleaseDateItem> ReleaseDates { get; set; } = new List<TmdbReleaseDateItem>();
}
