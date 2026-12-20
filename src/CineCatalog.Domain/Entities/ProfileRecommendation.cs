using CineCatalog_API.Domain.Exceptions;

namespace CineCatalog_API.Domain.Entities;

// Curadoria pública explícita, independente da privacidade dos favoritos.
public sealed class ProfileRecommendation
{
    private ProfileRecommendation() { }
    public Guid UserId { get; private set; }
    public Guid MovieId { get; private set; }
    public int Position { get; private set; }
    public Movie Movie { get; private set; } = null!;

    public static ProfileRecommendation[] Select(Guid owner, Guid[] movies)
    {
        if (owner == Guid.Empty || movies.Length > 8 || movies.Contains(Guid.Empty)
            || movies.Distinct().Count() != movies.Length)
            throw new DomainValidationException("Escolha até oito filmes diferentes.");
        return movies.Select((movie, index) => new ProfileRecommendation
            { UserId = owner, MovieId = movie, Position = index }).ToArray();
    }
}
