using Newtonsoft.Json;

namespace CineCatalog_API.Infrastructure.ExternalServices.Tmdb.Contracts;

public class TmdbReleaseDateItem
{
    [JsonProperty("certification")]
    public string Certification { get; set; } = string.Empty;
}
