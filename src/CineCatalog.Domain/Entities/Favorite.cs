using CineCatalog_API.Domain.Exceptions;

namespace CineCatalog_API.Domain.Entities;

public sealed class Favorite
{
    private Favorite()
    {
    }

    public Guid UserId { get; private set; }
    public Guid MovieId { get; private set; }
    public User User { get; private set; } = null!;
    public Movie Movie { get; private set; } = null!;

    public static Favorite Create(Guid userId, Guid movieId)
    {
        if (userId == Guid.Empty || movieId == Guid.Empty)
        {
            throw new DomainValidationException("Usuário e filme devem possuir identificadores válidos.");
        }

        return new Favorite { UserId = userId, MovieId = movieId };
    }
}
