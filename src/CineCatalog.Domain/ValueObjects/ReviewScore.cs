using CineCatalog_API.Domain.Exceptions;

namespace CineCatalog_API.Domain.ValueObjects;

public sealed record ReviewScore
{
    private ReviewScore(int value)
    {
        Value = value;
    }

    public int Value { get; }

    // A escala mantém os valores históricos: F=1, D=2, C=3, B=4, A=5 e S=6.
    public const int MaxValue = 6;
    public const string InvalidMessage = "Escolha uma nota: S, A, B, C, D ou F.";

    public static ReviewScore From(int value)
    {
        if (value is < 1 or > MaxValue)
        {
            throw new DomainValidationException(InvalidMessage);
        }

        return new ReviewScore(value);
    }

    public override string ToString() => Value.ToString();
}
