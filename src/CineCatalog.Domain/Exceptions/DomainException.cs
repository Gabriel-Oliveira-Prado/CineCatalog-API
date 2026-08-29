namespace CineCatalog_API.Domain.Exceptions;

public abstract class DomainException : Exception
{
    protected DomainException(string message) : base(message)
    {
    }
}

public sealed class DomainValidationException : DomainException
{
    public DomainValidationException(string message) : base(message)
    {
    }
}

public sealed class DuplicateReviewException : DomainException
{
    public DuplicateReviewException() : base("Você já avaliou este filme anteriormente.")
    {
    }
}

public sealed class ReviewNotFoundDomainException : DomainException
{
    public ReviewNotFoundDomainException() : base("Avaliação não encontrada para este filme.")
    {
    }
}

public sealed class ReviewOwnershipException : DomainException
{
    public ReviewOwnershipException() : base("Você só pode alterar suas próprias avaliações.")
    {
    }
}

public sealed class InactiveUserException : DomainException
{
    public InactiveUserException() : base("Esta conta está desativada.")
    {
    }
}
