namespace CineCatalog_API.Application.Ports;

/// <summary>Distingue seguir alguém de ser seguido por essa pessoa.</summary>
public record Relation(bool Following, bool FollowsYou);
