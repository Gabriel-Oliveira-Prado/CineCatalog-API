using CineCatalog_API.Domain.Exceptions;

namespace CineCatalog_API.Domain.ValueObjects;

public sealed record StreamingOffer
{
    private StreamingOffer(int providerId, string name, string availability, string? link, string? logoPath)
    {
        ProviderId = providerId;
        Name = name;
        Availability = availability;
        Link = link;
        LogoPath = logoPath;
    }

    public int ProviderId { get; }
    public string Name { get; }
    public string Availability { get; }
    public string? Link { get; }
    public string? LogoPath { get; }

    public static StreamingOffer Create(int providerId, string name, string? availability, string? link, string? logoPath)
    {
        var normalizedName = name?.Trim() ?? string.Empty;
        if (providerId < 0 || normalizedName.Length == 0)
        {
            throw new DomainValidationException("Uma oferta de streaming deve possuir provedor válido.");
        }

        return new StreamingOffer(
            providerId,
            normalizedName,
            string.IsNullOrWhiteSpace(availability) ? "Disponível" : availability.Trim(),
            string.IsNullOrWhiteSpace(link) ? null : link.Trim(),
            string.IsNullOrWhiteSpace(logoPath) ? null : logoPath.Trim());
    }
}

public sealed class StreamingCatalog
{
    private readonly IReadOnlyList<StreamingOffer> _offers;

    private StreamingCatalog(IReadOnlyList<StreamingOffer> offers)
    {
        _offers = offers;
    }

    public static StreamingCatalog Empty { get; } = new(Array.Empty<StreamingOffer>());
    public IReadOnlyList<StreamingOffer> Offers => _offers;

    public static StreamingCatalog Create(IEnumerable<StreamingOffer>? offers)
    {
        if (offers is null)
        {
            return Empty;
        }

        var normalized = offers
            .GroupBy(offer => offer.ProviderId > 0
                ? $"id:{offer.ProviderId}"
                : $"name:{offer.Name.ToUpperInvariant()}")
            .Select(group =>
            {
                var first = group.First();
                var availability = string.Join(" · ", group
                    .Select(offer => offer.Availability)
                    .Distinct(StringComparer.OrdinalIgnoreCase));

                return StreamingOffer.Create(
                    first.ProviderId,
                    first.Name,
                    availability,
                    group.Select(offer => offer.Link).FirstOrDefault(link => !string.IsNullOrWhiteSpace(link)),
                    group.Select(offer => offer.LogoPath).FirstOrDefault(path => !string.IsNullOrWhiteSpace(path)));
            })
            .OrderBy(offer => offer.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return normalized.Length == 0 ? Empty : new StreamingCatalog(normalized);
    }
}
