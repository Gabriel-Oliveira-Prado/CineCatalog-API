using System.Text.Json;
using CineCatalog_API.Domain.ValueObjects;

namespace CineCatalog_API.Application.DTOs;

public class StreamingPlatformResponse
{
    public int ProviderId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Availability { get; set; } = string.Empty;
    public string? Link { get; set; }
    public string? LogoPath { get; set; }
}

public class StreamingAvailabilityResponse
{
    public string Region { get; set; } = "BR";
    public string Source { get; set; } = "JustWatch via TMDB";
    public string? Link { get; set; }
    public List<StreamingPlatformResponse> Platforms { get; set; } = new();
}

/// <summary>
/// Maps the legacy HTTP string field into the domain value object. Persistence has its
/// own codec in Infrastructure so the application core does not depend on EF or SQL.
/// </summary>
public static class StreamingPlatformsJson
{
    public static StreamingCatalog ToDomain(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return StreamingCatalog.Empty;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return StreamingCatalog.Empty;
            }

            var offers = new List<StreamingOffer>();
            foreach (var item in document.RootElement.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var name = GetString(item, "name") ?? GetString(item, "providerName");
                if (string.IsNullOrWhiteSpace(name))
                {
                    continue;
                }

                offers.Add(StreamingOffer.Create(
                    GetInt(item, "providerId"),
                    name,
                    GetString(item, "availability"),
                    GetString(item, "link") ?? GetString(item, "url"),
                    GetString(item, "logoPath")));
            }

            return StreamingCatalog.Create(offers);
        }
        catch (JsonException)
        {
            return StreamingCatalog.Empty;
        }
    }

    public static List<StreamingPlatformResponse> ToResponse(StreamingCatalog catalog)
    {
        return (catalog ?? StreamingCatalog.Empty).Offers
            .Select(offer => new StreamingPlatformResponse
            {
                ProviderId = offer.ProviderId,
                Name = offer.Name,
                Availability = offer.Availability,
                Link = offer.Link,
                LogoPath = offer.LogoPath
            })
            .ToList();
    }

    // Compatibility helpers retained for callers that still work with the public DTO.
    public static List<StreamingPlatformResponse> Deserialize(string? json) => ToResponse(ToDomain(json));

    public static string Serialize(IEnumerable<StreamingPlatformResponse> platforms)
    {
        var catalog = StreamingCatalog.Create(platforms.Select(platform => StreamingOffer.Create(
            platform.ProviderId,
            platform.Name,
            platform.Availability,
            platform.Link,
            platform.LogoPath)));

        return JsonSerializer.Serialize(ToResponse(catalog), new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });
    }

    private static string? GetString(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;
    }

    private static int GetInt(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var property) && property.TryGetInt32(out var value)
            ? value
            : 0;
    }
}
