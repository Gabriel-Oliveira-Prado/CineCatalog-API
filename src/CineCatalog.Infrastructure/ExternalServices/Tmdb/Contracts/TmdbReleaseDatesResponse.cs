using Newtonsoft.Json;

namespace CineCatalog_API.Infrastructure.ExternalServices.Tmdb.Contracts;

public class TmdbReleaseDatesResponse
{
    [JsonProperty("results")]
    public List<TmdbReleaseDatesResult> Results { get; set; } = new List<TmdbReleaseDatesResult>();
}
