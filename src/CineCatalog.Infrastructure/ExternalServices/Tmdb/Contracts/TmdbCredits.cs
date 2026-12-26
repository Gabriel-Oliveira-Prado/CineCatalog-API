using Newtonsoft.Json;

namespace CineCatalog_API.Infrastructure.ExternalServices.Tmdb.Contracts;

public class TmdbCredits
{
    [JsonProperty("cast")]
    public List<TmdbCastMember> Cast { get; set; } = new List<TmdbCastMember>();

    [JsonProperty("crew")]
    public List<TmdbCrewMember> Crew { get; set; } = new List<TmdbCrewMember>();
}
