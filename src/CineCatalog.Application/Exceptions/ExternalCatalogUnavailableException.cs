namespace CineCatalog_API.Application.Exceptions;

public sealed class ExternalCatalogUnavailableException : Exception
{
    public ExternalCatalogUnavailableException(string message) : base(message)
    {
    }

    public ExternalCatalogUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
