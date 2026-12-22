using System.Net.Http.Headers;
using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Infrastructure.ExternalServices.Tmdb.Contracts;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;

namespace CineCatalog_API.Infrastructure.ExternalServices.Tmdb;

/// <summary>
/// TMDb adapter and anti-corruption layer. Wire DTOs and provider-specific translation
/// stay here; the application only receives provider-neutral catalog models.
/// </summary>
public sealed partial class TmdbClient : IExternalMovieCatalog
{
    private const long MaximumJsonResponseBytes = 2 * 1024 * 1024;
    private static readonly JsonSerializerSettings JsonSettings = new()
    {
        DateParseHandling = DateParseHandling.None,
        MaxDepth = 64,
        MissingMemberHandling = MissingMemberHandling.Ignore,
        NullValueHandling = NullValueHandling.Ignore
    };

    private readonly HttpClient _httpClient;
    private readonly TmdbSettings _settings;

    public TmdbClient(HttpClient httpClient, IOptions<TmdbSettings> settings)
    {
        _httpClient = httpClient;
        _settings = settings.Value;
        _httpClient.Timeout = Timeout.InfiniteTimeSpan;
        _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        if (!string.IsNullOrEmpty(_settings.ApiKey) && _settings.ApiKey.Length > 50)
        {
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _settings.ApiKey);
        }
    }

    public async Task<IReadOnlyList<ExternalMovieReference>> SearchAsync(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return Array.Empty<ExternalMovieReference>();
        }

        try
        {
            var parameters = new Dictionary<string, string> { ["query"] = query, ["language"] = "pt-BR" };
            var first = await GetJsonAsync<TmdbSearchResponse>(BuildUrl("search/movie", parameters));
            if (first is null) return Array.Empty<ExternalMovieReference>();

            // Busca mais candidatos antes do corte por relevância, sem percorrer páginas ilimitadas.
            if (first.TotalPages > 1 && query.Length >= 3)
            {
                parameters["page"] = "2";
                try
                {
                    var second = await GetJsonAsync<TmdbSearchResponse>(BuildUrl("search/movie", parameters));
                    if (second is not null) first.Results.AddRange(second.Results);
                }
                catch (Exception exception) when (IsExternalApiFailure(exception))
                {
                    // A primeira página ainda é útil se a complementar falhar.
                }
            }
            return ToReferences(first.Results);
        }
        catch (Exception exception) when (IsExternalApiFailure(exception))
        {
            throw new ExternalCatalogUnavailableException(
                "O serviço do catálogo externo está temporariamente indisponível. Erro ao buscar filmes.",
                exception);
        }
    }

    public async Task<IReadOnlyList<ExternalMovieReference>> GetTrendingAsync()
    {
        try
        {
            var response = await GetJsonAsync<TmdbSearchResponse>(BuildUrl("movie/popular", new Dictionary<string, string>
            {
                ["language"] = "pt-BR"
            }));
            return ToReferences(response?.Results);
        }
        catch (Exception exception) when (IsExternalApiFailure(exception))
        {
            throw new ExternalCatalogUnavailableException(
                "O serviço do catálogo externo está temporariamente indisponível. Erro ao obter filmes populares.",
                exception);
        }
    }

    public async Task<ExternalMovieDetails?> GetDetailsAsync(int externalMovieId)
    {
        try
        {
            var details = await GetMovieDetailsAsync(externalMovieId);
            if (details is null)
            {
                return null;
            }

            var credits = details.Credits;
            var director = string.Join(", ", DirectorNames(credits));
            if (director.Length == 0) director = "Desconhecido";
            var cast = string.Join(", ", credits.Cast.Take(5).Select(member => member.Name));
            if (string.IsNullOrWhiteSpace(cast))
            {
                cast = "Elenco não disponível";
            }

            var releaseYear = ParseReleaseYear(details.ReleaseDate);
            var genreNames = details.Genres.Select(genre => genre.Name).Where(name => !string.IsNullOrWhiteSpace(name)).ToList();
            var overview = details.Overview?.Trim();
            var synopsis = string.IsNullOrEmpty(overview) ? "Sinopse indisponível em português."
                : overview.Length > 4000 ? overview[..3999] + "…" : overview;
            var description = synopsis.Length > 200 ? synopsis[..197] + "..." : synopsis;

            return new ExternalMovieDetails(
                details.Id,
                details.Title,
                releaseYear,
                details.Runtime ?? 0,
                BuildImageUrl(details.PosterPath, _settings.ImageBaseUrl) ?? string.Empty,
                BuildImageUrl(details.BackdropPath, "https://image.tmdb.org/t/p/w1280"),
                await GetTrailerUrlAsync(externalMovieId, details.Videos) ?? string.Empty,
                director,
                cast,
                description,
                synopsis,
                GetCertification(details.ReleaseDates),
                genreNames,
                details.Providers is null ? null : MapAvailability(details.Providers, details.Title).Offers, details.Popularity);
        }
        catch (Exception exception) when (IsExternalApiFailure(exception))
        {
            throw new ExternalCatalogUnavailableException(
                $"O serviço do catálogo externo está temporariamente indisponível. Erro ao obter detalhes do filme ID {externalMovieId}.",
                exception);
        }
    }

    public async Task<ExternalStreamingAvailability?> GetStreamingAvailabilityAsync(
        int externalMovieId,
        string movieTitle)
    {
        TmdbWatchProvidersResponse? response;
        try
        {
            response = await GetJsonAsync<TmdbWatchProvidersResponse>(
                BuildUrl($"movie/{externalMovieId}/watch/providers"));
        }
        catch (Exception exception) when (IsExternalApiFailure(exception))
        {
            return null;
        }

        if (response is null)
        {
            return null;
        }

        return MapAvailability(response, movieTitle);
    }

    private ExternalStreamingAvailability MapAvailability(TmdbWatchProvidersResponse response, string movieTitle)
    {
        var region = WatchRegion;
        response.Results.TryGetValue(region, out var providers);
        var offers = new List<ExternalStreamingOffer>();
        AddOffers(offers, providers?.Flatrate, "Assinatura", movieTitle);
        AddOffers(offers, providers?.Free, "Grátis", movieTitle);
        AddOffers(offers, providers?.Ads, "Com anúncios", movieTitle);
        AddOffers(offers, providers?.Rent, "Aluguel", movieTitle);
        AddOffers(offers, providers?.Buy, "Compra", movieTitle);

        return new ExternalStreamingAvailability(region, providers?.Link, offers);
    }

    private async Task<TmdbMovieDetails?> GetMovieDetailsAsync(int id)
    {
        return await GetJsonAsync<TmdbMovieDetails>(BuildUrl($"movie/{id}", new Dictionary<string, string>
        {
            ["language"] = "pt-BR",
            ["append_to_response"] = "credits,videos,release_dates,watch/providers"
        }));
    }

    private static string[] DirectorNames(TmdbCredits credits) => credits.Crew
        .Where(member => string.Equals(member.Job, "Director", StringComparison.OrdinalIgnoreCase))
        .Select(member => member.Name?.Trim()).OfType<string>().Where(name => name.Length > 0)
        .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    public async Task<IReadOnlyList<CastCredit>> GetCastAsync(int id) => (await GetFilmCreditsAsync(id)).Cast;

    public async Task<FilmCredits> GetFilmCreditsAsync(int id)
    {
        var credits = await GetCreditsAsync(id);
        var cast = credits.Cast.Where(c=>!string.IsNullOrWhiteSpace(c.Name)).Take(20)
            .Select(c=>new CastCredit(c.Name,c.Character,BuildImageUrl(c.ProfilePath,"https://image.tmdb.org/t/p/w185"))).ToList();
        return new(cast, DirectorNames(credits));
    }

    private async Task<TmdbCredits> GetCreditsAsync(int id)
    {
        return await GetJsonAsync<TmdbCredits>(BuildUrl($"movie/{id}/credits", new Dictionary<string, string>
        {
            ["language"] = "pt-BR"
        })) ?? new TmdbCredits();
    }

    private async Task<string?> GetTrailerUrlAsync(int id, TmdbVideosResponse videos)
    {
        try
        {
            var trailer = FindTrailer(videos.Results);
            if (trailer is null)
            {
                var query = new Dictionary<string, string> { ["language"] = "en-US" };
                var response = await GetJsonAsync<TmdbVideosResponse>(BuildUrl($"movie/{id}/videos", query));
                trailer = FindTrailer(response?.Results);
            }

            return trailer is null ? null : $"https://www.youtube.com/watch?v={trailer.Key}";
        }
        catch (Exception exception) when (IsExternalApiFailure(exception))
        {
            return null;
        }
    }

    private static string GetCertification(TmdbReleaseDatesResponse response)
    {
        var certification = FindCertification(response, "BR");
        if (!string.IsNullOrWhiteSpace(certification)) return certification;
        certification = FindCertification(response, "US");
        return string.IsNullOrWhiteSpace(certification) ? "Livre" : MapUsCertificationToBr(certification);
    }

    private async Task<T?> GetJsonAsync<T>(string url, CancellationToken ct = default)
    {
        using var response = await _httpClient.GetAsync(url, ct);
        if (response.Headers.Contains(TmdbHttpClientBuilderExtensions.FallbackHeaderName))
        {
            return default;
        }

        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > MaximumJsonResponseBytes)
        {
            throw new JsonException("A resposta JSON do TMDb excedeu o limite permitido.");
        }

        await response.Content.LoadIntoBufferAsync(MaximumJsonResponseBytes);
        var json = await response.Content.ReadAsStringAsync();
        return string.IsNullOrWhiteSpace(json) ? default : JsonConvert.DeserializeObject<T>(json, JsonSettings);
    }

    private IReadOnlyList<ExternalMovieReference> ToReferences(IEnumerable<TmdbSearchResult>? results)
    {
        return (results ?? Array.Empty<TmdbSearchResult>())
            .Select(result => new ExternalMovieReference(
                result.Id,
                result.Title,
                BuildImageUrl(result.PosterPath, _settings.ImageBaseUrl),
                result.Popularity,
                result.VoteCount,
                result.OriginalTitle,
                result.ReleaseDate))
            .ToList();
    }

    private static void AddOffers(
        ICollection<ExternalStreamingOffer> destination,
        IEnumerable<TmdbWatchProvider>? providers,
        string availability,
        string movieTitle)
    {
        foreach (var provider in providers ?? Array.Empty<TmdbWatchProvider>())
        {
            destination.Add(new ExternalStreamingOffer(
                provider.ProviderId,
                provider.ProviderName,
                availability,
                GetDirectPlatformLink(provider.ProviderName, movieTitle),
                provider.LogoPath));
        }
    }

    private static string? BuildImageUrl(string? path, string baseUrl)
    {
        return string.IsNullOrWhiteSpace(path)
            ? null
            : $"{baseUrl.TrimEnd('/')}/{path.TrimStart('/')}";
    }

    private static int ParseReleaseYear(string? releaseDate)
    {
        if (DateTime.TryParse(releaseDate, out var parsed))
        {
            return parsed.Year;
        }

        return releaseDate?.Length >= 4 && int.TryParse(releaseDate[..4], out var year) ? year : 0;
    }

    private static string? FindCertification(TmdbReleaseDatesResponse? response, string country)
    {
        return response?.Results
            .FirstOrDefault(result => result.Iso3166.Equals(country, StringComparison.OrdinalIgnoreCase))
            ?.ReleaseDates.FirstOrDefault(item => !string.IsNullOrWhiteSpace(item.Certification))
            ?.Certification;
    }

    private static TmdbVideo? FindTrailer(IEnumerable<TmdbVideo>? videos)
    {
        return videos?.FirstOrDefault(video =>
                   video.Site.Equals("YouTube", StringComparison.OrdinalIgnoreCase)
                   && video.Type.Equals("Trailer", StringComparison.OrdinalIgnoreCase))
               ?? videos?.FirstOrDefault(video => video.Site.Equals("YouTube", StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsExternalApiFailure(Exception exception)
    {
        return exception is HttpRequestException or TaskCanceledException or JsonException;
    }

    private static string MapUsCertificationToBr(string certification)
    {
        return certification.ToUpperInvariant() switch
        {
            "G" or "PG" => "Livre",
            "PG-13" => "12",
            "R" => "16",
            "NC-17" => "18",
            _ => "Livre"
        };
    }

    private static string GetDirectPlatformLink(string providerName, string movieTitle)
    {
        var query = Uri.EscapeDataString(movieTitle);
        var name = providerName.ToLowerInvariant();
        if (name.Contains("netflix")) return $"https://www.netflix.com/search?q={query}";
        if (name.Contains("disney")) return "https://www.disneyplus.com/";
        if (name.Contains("prime video") || name.Contains("amazon")) return $"https://www.primevideo.com/search/ref=atv_sr_filter?phrase={query}";
        if (name.Contains("hbo") || name.Contains("max")) return "https://www.max.com/";
        if (name.Contains("globoplay")) return $"https://globoplay.globo.com/busca/?q={query}";
        if (name.Contains("apple") || name.Contains("itunes")) return "https://tv.apple.com/";
        if (name.Contains("google play") || name.Contains("googleplay")) return $"https://play.google.com/store/search?q={query}&c=movies";
        if (name.Contains("paramount")) return "https://www.paramountplus.com/";
        if (name.Contains("telecine")) return $"https://globoplay.globo.com/busca/?q={query}";
        if (name.Contains("claro")) return "https://www.clarotvmais.com.br/";
        if (name.Contains("youtube")) return $"https://www.youtube.com/results?search_query={query}";
        if (name.Contains("mercado")) return "https://play.mercadolivre.com.br/";

        return $"https://www.google.com/search?q=assistir+{Uri.EscapeDataString($"{movieTitle} {providerName}")}";
    }

    private string BuildUrl(string path, IReadOnlyDictionary<string, string>? queryParameters = null)
    {
        var url = $"{_settings.BaseUrl.TrimEnd('/')}/{path.TrimStart('/')}";
        var queries = new List<string>();
        var usesBearerToken = !string.IsNullOrEmpty(_settings.ApiKey) && _settings.ApiKey.Length > 50;
        if (!usesBearerToken && !string.IsNullOrEmpty(_settings.ApiKey))
        {
            queries.Add($"api_key={Uri.EscapeDataString(_settings.ApiKey)}");
        }

        if (queryParameters is not null)
        {
            queries.AddRange(queryParameters.Select(parameter =>
                $"{Uri.EscapeDataString(parameter.Key)}={Uri.EscapeDataString(parameter.Value)}"));
        }

        return queries.Count == 0 ? url : $"{url}?{string.Join("&", queries)}";
    }
}
