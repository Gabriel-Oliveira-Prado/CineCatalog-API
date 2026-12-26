using Newtonsoft.Json;

namespace CineCatalog_API.Infrastructure.ExternalServices.Tmdb.Contracts;

public class TmdbSearchResponse
{
    [JsonProperty("total_pages")]
    public int TotalPages { get; set; }

    [JsonProperty("results")]
    public List<TmdbSearchResult> Results { get; set; } = new List<TmdbSearchResult>();
}
