using System.Text.Json;
using CineCatalog_API.Domain.ValueObjects;
using CineCatalog_API.Application.DTOs;

namespace CineCatalog_API.Application.Mappings;

/// <summary>Converte o campo JSON de plataformas em objetos de domínio e as ofertas em respostas HTTP.</summary>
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

    // Compatibilidade com a representação JSON das plataformas.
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
