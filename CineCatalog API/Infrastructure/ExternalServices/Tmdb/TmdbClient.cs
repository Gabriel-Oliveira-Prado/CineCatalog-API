using System.Net.Http.Headers;
using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Interfaces;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;

namespace CineCatalog_API.Infrastructure.ExternalServices.Tmdb;

public sealed class TmdbClient : ITmdbClient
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

        // Polly is the single timeout authority for this client.
        _httpClient.Timeout = Timeout.InfiniteTimeSpan;
        _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        if (!string.IsNullOrEmpty(_settings.ApiKey) && _settings.ApiKey.Length > 50)
        {
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _settings.ApiKey);
        }
    }

    public async Task<List<TmdbSearchResult>> SearchMoviesAsync(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return new List<TmdbSearchResult>();
        }

        try
        {
            var url = BuildUrl("search/movie", new Dictionary<string, string>
            {
                ["query"] = query,
                ["language"] = "pt-BR"
            });

            var response = await GetJsonAsync<TmdbSearchResponse>(url);
            return response?.Results ?? new List<TmdbSearchResult>();
        }
        catch (Exception ex) when (IsExternalApiFailure(ex))
        {
            throw new TmdbUnavailableException("O serviço do TMDb está temporariamente indisponível. Erro ao buscar filmes.", ex);
        }
    }

    public async Task<TmdbMovieDetails> GetMovieDetailsAsync(int tmdbId)
    {
        try
        {
            var url = BuildUrl($"movie/{tmdbId}", new Dictionary<string, string>
            {
                ["language"] = "pt-BR"
            });

            var details = await GetJsonAsync<TmdbMovieDetails>(url);
            return details ?? throw new TmdbUnavailableException(
                $"Não foi possível obter os detalhes do filme TMDb ID {tmdbId}.");
        }
        catch (Exception ex) when (IsExternalApiFailure(ex))
        {
            throw new TmdbUnavailableException(
                $"O serviço do TMDb está temporariamente indisponível. Erro ao obter detalhes do filme ID {tmdbId}.",
                ex);
        }
    }

    public async Task<TmdbCredits> GetCreditsAsync(int tmdbId)
    {
        try
        {
            var url = BuildUrl($"movie/{tmdbId}/credits", new Dictionary<string, string>
            {
                ["language"] = "pt-BR"
            });

            return await GetJsonAsync<TmdbCredits>(url) ?? new TmdbCredits();
        }
        catch (Exception ex) when (IsExternalApiFailure(ex))
        {
            throw new TmdbUnavailableException(
                $"O serviço do TMDb está temporariamente indisponível. Erro ao obter créditos do filme ID {tmdbId}.",
                ex);
        }
    }

    public async Task<string?> GetTrailerUrlAsync(int tmdbId)
    {
        try
        {
            var queryParams = new Dictionary<string, string> { ["language"] = "pt-BR" };
            var response = await GetJsonAsync<TmdbVideosResponse>(
                BuildUrl($"movie/{tmdbId}/videos", queryParams));
            var video = FindTrailer(response?.Results);

            if (video == null)
            {
                queryParams["language"] = "en-US";
                response = await GetJsonAsync<TmdbVideosResponse>(
                    BuildUrl($"movie/{tmdbId}/videos", queryParams));
                video = FindTrailer(response?.Results);
            }

            return video != null ? $"https://www.youtube.com/watch?v={video.Key}" : null;
        }
        catch (Exception ex) when (IsExternalApiFailure(ex))
        {
            return null;
        }
    }

    public async Task<TmdbWatchProvidersResponse?> GetWatchProvidersAsync(int tmdbId)
    {
        try
        {
            return await GetJsonAsync<TmdbWatchProvidersResponse>(
                BuildUrl($"movie/{tmdbId}/watch/providers"));
        }
        catch (Exception ex) when (IsExternalApiFailure(ex))
        {
            return null;
        }
    }

    public async Task<List<TmdbSearchResult>> GetTrendingMoviesAsync()
    {
        try
        {
            var url = BuildUrl("movie/popular", new Dictionary<string, string>
            {
                ["language"] = "pt-BR"
            });

            var response = await GetJsonAsync<TmdbSearchResponse>(url);
            return response?.Results ?? new List<TmdbSearchResult>();
        }
        catch (Exception ex) when (IsExternalApiFailure(ex))
        {
            throw new TmdbUnavailableException(
                "O serviço do TMDb está temporariamente indisponível. Erro ao obter filmes populares.",
                ex);
        }
    }

    public async Task<string> GetReleaseDateCertificationAsync(int tmdbId)
    {
        try
        {
            var response = await GetJsonAsync<TmdbReleaseDatesResponse>(
                BuildUrl($"movie/{tmdbId}/release_dates"));
            if (response == null)
            {
                return "Livre";
            }

            var brResult = response.Results.FirstOrDefault(result =>
                result.Iso3166.Equals("BR", StringComparison.OrdinalIgnoreCase));
            var certification = brResult?.ReleaseDates
                .FirstOrDefault(date => !string.IsNullOrWhiteSpace(date.Certification))
                ?.Certification;
            if (!string.IsNullOrWhiteSpace(certification))
            {
                return certification;
            }

            var usResult = response.Results.FirstOrDefault(result =>
                result.Iso3166.Equals("US", StringComparison.OrdinalIgnoreCase));
            certification = usResult?.ReleaseDates
                .FirstOrDefault(date => !string.IsNullOrWhiteSpace(date.Certification))
                ?.Certification;

            return !string.IsNullOrWhiteSpace(certification)
                ? MapUsCertificationToBr(certification)
                : "Livre";
        }
        catch (Exception ex) when (IsExternalApiFailure(ex))
        {
            return "Livre";
        }
    }

    private async Task<T?> GetJsonAsync<T>(string url)
    {
        using var response = await _httpClient.GetAsync(url);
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
        return string.IsNullOrWhiteSpace(json)
            ? default
            : JsonConvert.DeserializeObject<T>(json, JsonSettings);
    }

    private static TmdbVideo? FindTrailer(IEnumerable<TmdbVideo>? videos)
    {
        if (videos == null)
        {
            return null;
        }

        return videos.FirstOrDefault(video =>
                   video.Site.Equals("YouTube", StringComparison.OrdinalIgnoreCase)
                   && video.Type.Equals("Trailer", StringComparison.OrdinalIgnoreCase))
               ?? videos.FirstOrDefault(video =>
                   video.Site.Equals("YouTube", StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsExternalApiFailure(Exception exception)
    {
        return exception is HttpRequestException or TaskCanceledException or JsonException;
    }

    private static string MapUsCertificationToBr(string certification)
    {
        return certification.ToUpperInvariant() switch
        {
            "G" => "Livre",
            "PG" => "Livre",
            "PG-13" => "12",
            "R" => "16",
            "NC-17" => "18",
            _ => "Livre"
        };
    }

    private string BuildUrl(string path, IReadOnlyDictionary<string, string>? queryParams = null)
    {
        var url = $"{_settings.BaseUrl.TrimEnd('/')}/{path.TrimStart('/')}";
        var queries = new List<string>();

        var isV4Token = !string.IsNullOrEmpty(_settings.ApiKey) && _settings.ApiKey.Length > 50;
        if (!isV4Token && !string.IsNullOrEmpty(_settings.ApiKey))
        {
            queries.Add($"api_key={Uri.EscapeDataString(_settings.ApiKey)}");
        }

        if (queryParams != null)
        {
            queries.AddRange(queryParams.Select(parameter =>
                $"{Uri.EscapeDataString(parameter.Key)}={Uri.EscapeDataString(parameter.Value)}"));
        }

        return queries.Count > 0 ? $"{url}?{string.Join("&", queries)}" : url;
    }
}
