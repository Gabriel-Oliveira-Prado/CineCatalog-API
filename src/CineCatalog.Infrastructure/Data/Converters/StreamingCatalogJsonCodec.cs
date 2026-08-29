using System.Text.Json;
using CineCatalog_API.Domain.ValueObjects;

namespace CineCatalog_API.Infrastructure.Data.Converters;

public static class StreamingCatalogJsonCodec
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public static string Serialize(StreamingCatalog? catalog)
    {
        var payload = (catalog ?? StreamingCatalog.Empty).Offers.Select(offer => new StoredOffer
        {
            ProviderId = offer.ProviderId,
            Name = offer.Name,
            Availability = offer.Availability,
            Link = offer.Link,
            LogoPath = offer.LogoPath
        });
        return JsonSerializer.Serialize(payload, Options);
    }

    public static StreamingCatalog Deserialize(string? json)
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
                var name = ReadString(item, "name") ?? ReadString(item, "providerName");
                if (string.IsNullOrWhiteSpace(name))
                {
                    continue;
                }

                offers.Add(StreamingOffer.Create(
                    ReadInt(item, "providerId"),
                    name,
                    ReadString(item, "availability"),
                    ReadString(item, "link") ?? ReadString(item, "url"),
                    ReadString(item, "logoPath")));
            }

            return StreamingCatalog.Create(offers);
        }
        catch (JsonException)
        {
            return StreamingCatalog.Empty;
        }
    }

    private static string? ReadString(JsonElement item, string name)
    {
        return item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static int ReadInt(JsonElement item, string name)
    {
        return item.TryGetProperty(name, out var value) && value.TryGetInt32(out var result) ? result : 0;
    }

    private sealed class StoredOffer
    {
        public int ProviderId { get; init; }
        public string Name { get; init; } = string.Empty;
        public string Availability { get; init; } = string.Empty;
        public string? Link { get; init; }
        public string? LogoPath { get; init; }
    }
}
