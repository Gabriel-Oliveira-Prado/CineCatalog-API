using Newtonsoft.Json;

namespace CineCatalog_API.Infrastructure.ExternalServices.Tmdb.Contracts;

public class TmdbMovieDetails
{
    [JsonProperty("popularity")]
    public double Popularity { get; set; }

    [JsonProperty("belongs_to_collection")]
    public TmdbSeries? Series { get; set; }

    [JsonProperty("watch/providers")]
    public TmdbWatchProvidersResponse? Providers { get; set; }

    [JsonProperty("credits")]
    public TmdbCredits Credits { get; set; } = new();

    [JsonProperty("videos")]
    public TmdbVideosResponse Videos { get; set; } = new();

    [JsonProperty("release_dates")]
    public TmdbReleaseDatesResponse ReleaseDates { get; set; } = new();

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

    [JsonProperty("runtime")]
    public int? Runtime { get; set; }

    [JsonProperty("genres")]
    public List<TmdbGenre> Genres { get; set; } = new List<TmdbGenre>();
}
