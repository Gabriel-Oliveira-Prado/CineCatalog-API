namespace CineCatalog_API.Application.Ports;

/// <summary>Evento privado que aponta para o filme e para a conversa de origem.</summary>
public record Interaction(Guid Id, Guid MovieId, string MovieTitle, Guid ReviewId,
    string Kind, string Author, DateTime CreatedAt);
