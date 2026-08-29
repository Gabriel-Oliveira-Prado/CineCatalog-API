using System.Net.Mail;
using CineCatalog_API.Domain.Exceptions;

namespace CineCatalog_API.Domain.ValueObjects;

public sealed record EmailAddress
{
    private EmailAddress(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static EmailAddress Create(string? value)
    {
        var normalized = value?.Trim().ToLowerInvariant() ?? string.Empty;
        if (normalized.Length == 0 || normalized.Length > 250
            || !MailAddress.TryCreate(normalized, out var parsed)
            || !string.Equals(parsed.Address, normalized, StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainValidationException("E-mail em formato inválido.");
        }

        return new EmailAddress(normalized);
    }

    public override string ToString() => Value;
}
