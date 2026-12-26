using Newtonsoft.Json;

namespace CineCatalog_API.Infrastructure.ExternalServices.Tmdb.Contracts;

public class TmdbVideosResponse
{
    [JsonProperty("results")]
    public List<TmdbVideo> Results { get; set; } = new List<TmdbVideo>();
}
