using System.Collections.Generic;
using Newtonsoft.Json;

namespace CineCatalog_API.Infrastructure.ExternalServices.Tmdb.Contracts
{
    public class TmdbSearchResponse
    {
        [JsonProperty("total_pages")]
        public int TotalPages { get; set; }

        [JsonProperty("results")]
        public List<TmdbSearchResult> Results { get; set; } = new List<TmdbSearchResult>();
    }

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

    public class TmdbSeries
    {
        [JsonProperty("id")] public int Id { get; set; }
        [JsonProperty("name")] public string Name { get; set; } = "";
        [JsonProperty("parts")] public List<TmdbSearchResult> Parts { get; set; } = new();
    }

    public class TmdbPlatforms
    {
        [JsonProperty("results")] public List<TmdbWatchProvider> Results { get; set; } = new();
    }

    public class TmdbGenre
    {
        [JsonProperty("id")]
        public int Id { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; } = string.Empty;
    }

    public class TmdbCredits
    {
        [JsonProperty("cast")]
        public List<TmdbCastMember> Cast { get; set; } = new List<TmdbCastMember>();

        [JsonProperty("crew")]
        public List<TmdbCrewMember> Crew { get; set; } = new List<TmdbCrewMember>();
    }

    public class TmdbCastMember
    {
        [JsonProperty("character")] public string? Character { get; set; }
        [JsonProperty("profile_path")] public string? ProfilePath { get; set; }
        [JsonProperty("name")]
        public string Name { get; set; } = string.Empty;
    }

    public class TmdbCrewMember
    {
        [JsonProperty("name")]
        public string Name { get; set; } = string.Empty;

        [JsonProperty("job")]
        public string Job { get; set; } = string.Empty;
    }

    public class TmdbVideosResponse
    {
        [JsonProperty("results")]
        public List<TmdbVideo> Results { get; set; } = new List<TmdbVideo>();
    }

    public class TmdbVideo
    {
        [JsonProperty("key")]
        public string Key { get; set; } = string.Empty;

        [JsonProperty("type")]
        public string Type { get; set; } = string.Empty;

        [JsonProperty("site")]
        public string Site { get; set; } = string.Empty;
    }

    public class TmdbReleaseDatesResponse
    {
        [JsonProperty("results")]
        public List<TmdbReleaseDatesResult> Results { get; set; } = new List<TmdbReleaseDatesResult>();
    }

    public class TmdbReleaseDatesResult
    {
        [JsonProperty("iso_3166_1")]
        public string Iso3166 { get; set; } = string.Empty;

        [JsonProperty("release_dates")]
        public List<TmdbReleaseDateItem> ReleaseDates { get; set; } = new List<TmdbReleaseDateItem>();
    }

    public class TmdbReleaseDateItem
    {
        [JsonProperty("certification")]
        public string Certification { get; set; } = string.Empty;
    }
}
