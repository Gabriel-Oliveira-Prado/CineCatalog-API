namespace CineCatalog_API.Application.DTOs;

/// <summary>Prévia local ou externa. O prefixo external- identifica filmes que ainda precisam de resolução.</summary>
public sealed record MoviePreview(string Id, string Title, string? ImageUrl, int ReleaseYear, bool Current = false);
