namespace CineCatalog_API.Application.Ports;

/// <summary>Informações de exibição do cartaz e média geral do filme.</summary>
public record ProfileMovie(Guid Id, string Title, string ImageUrl, int ReleaseYear, double AverageRating = 0);
