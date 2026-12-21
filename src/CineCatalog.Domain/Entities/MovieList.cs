using CineCatalog_API.Domain.Exceptions;

namespace CineCatalog_API.Domain.Entities;

// Uma lista nasce privada e é independente dos favoritos e de "Quero assistir".
public sealed class MovieList
{
    private readonly List<Movie> _movies = [];
    private MovieList() { }
    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string Name { get; private set; } = "";
    public bool IsPublic { get; private set; }
    public void SetVisibility(bool isPublic) => IsPublic = isPublic;

    public IReadOnlyCollection<Movie> Movies => _movies;

    public static MovieList Create(Guid userId, string name)
    {
        var list = new MovieList { Id = Guid.NewGuid(), UserId = userId };
        list.Rename(name);
        return list;
    }

    public void Rename(string name)
    {
        var value = name?.Trim();
        if (string.IsNullOrWhiteSpace(value) || value.Length > 80 || value.Any(char.IsControl))
            throw new DomainValidationException("Escolha um nome de 1 a 80 caracteres.");
        Name = value;
    }

    public void SetMembership(Movie movie, bool include)
    {
        if (!include) _movies.RemoveAll(m => m.Id == movie.Id);
        else if (_movies.All(m => m.Id != movie.Id)) _movies.Add(movie);
    }
}

public sealed class FavoriteHighlight
{
    public Guid UserId { get; private set; }
    public Guid MovieId { get; private set; }
    public int Position { get; private set; }
    public Favorite Favorite { get; private set; } = null!;
    private FavoriteHighlight() { }

    public static FavoriteHighlight[] Select(Guid owner, Guid[] ids)
    {
        if (ids.Length > 4 || ids.Contains(Guid.Empty) || ids.Distinct().Count() != ids.Length)
            throw new DomainValidationException("Selecione até quatro favoritos diferentes.");
        return ids.Select((id, index) => new FavoriteHighlight { UserId = owner, MovieId = id, Position = index }).ToArray();
    }
}

public sealed class Follow
{
    public Guid FollowerId { get; private set; }
    public Guid AuthorId { get; private set; }
    public User Author { get; private set; } = null!;
    private Follow() { }
    public static Follow Create(Guid follower, Guid author)
    {
        if (follower == author) throw new DomainValidationException("Não é possível seguir a si mesmo.");
        return new Follow { FollowerId = follower, AuthorId = author };
    }
}
