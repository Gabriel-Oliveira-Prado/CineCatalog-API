using CineCatalog_API.Domain.Exceptions;

namespace CineCatalog_API.Domain.ValueObjects;

public sealed record ReviewScore
{
    private ReviewScore(int value)
    {
        Value = value;
    }

    public int Value { get; }

    public static ReviewScore From(int value)
    {
        if (value is < 1 or > 5)
        {
            throw new DomainValidationException("A avaliação deve ser uma nota de 1 a 5.");
        }

        return new ReviewScore(value);
    }

    public override string ToString() => Value.ToString();
}
