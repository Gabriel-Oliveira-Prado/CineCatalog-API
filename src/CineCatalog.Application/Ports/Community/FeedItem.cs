namespace CineCatalog_API.Application.Ports;

/// <summary>Avaliação de uma pessoa seguida, incluindo o filme que originou a publicação.</summary>
public record FeedItem(Guid Id, FollowedPerson Author, ProfileMovie Movie, int Rating, string Comment,
    bool HasSpoiler, DateTime Date, bool Edited);
