using Newtonsoft.Json;

namespace CineCatalog_API.Infrastructure.ExternalServices.Tmdb.Contracts;

public class TmdbSearchResult
{
    [JsonProperty("original_title")]
    public string? OriginalTitle { get; set; }

    [JsonProperty("popularity")]
    public double Popularity { get; set; }

    [JsonProperty("vote_count")]
    public int VoteCount { get; set; }

    [JsonProperty("id")]
    public int Id { get; set; }

    [JsonProperty("title")]
    public string Title { get; set; } = string.Empty;

    [JsonProperty("release_date")]
    public string ReleaseDate { get; set; } = string.Empty;

    [JsonProperty("poster_path")]
    public string? PosterPath { get; set; }

    [JsonProperty("backdrop_path")]
    public string? BackdropPath { get; set; }

    [JsonProperty("overview")]
    public string Overview { get; set; } = string.Empty;
}
