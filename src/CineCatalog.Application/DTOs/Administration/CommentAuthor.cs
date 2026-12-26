namespace CineCatalog_API.Application.DTOs.Administration;

/// <summary>Conta selecionável na busca de autores. A pesquisa não lê os comentários da conta.</summary>
public sealed record CommentAuthor(Guid Id, string Title, string? Image);
