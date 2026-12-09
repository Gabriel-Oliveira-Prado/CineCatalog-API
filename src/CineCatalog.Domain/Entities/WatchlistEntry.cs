using CineCatalog_API.Domain.Exceptions;

namespace CineCatalog_API.Domain.Entities;

public sealed class WatchlistEntry
{
    private WatchlistEntry() {}

    public Guid UserId { get; private set; }
    public Guid MovieId { get; private set; }
    public DateTime AddedAt { get; private set; }
    public Movie Movie { get; private set; } = null!;

    public static WatchlistEntry Create(Guid userId, Guid movieId, DateTime now)
    {
        if (userId == Guid.Empty || movieId == Guid.Empty || now.Kind != DateTimeKind.Utc)
            throw new DomainValidationException("Usuário, filme e data UTC são obrigatórios.");
        return new WatchlistEntry { UserId = userId, MovieId = movieId, AddedAt = now };
    }
}
