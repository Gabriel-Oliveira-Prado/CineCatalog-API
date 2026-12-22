using CineCatalog_API.Domain.Exceptions;

namespace CineCatalog_API.Domain.Entities;

// Uma playlist nasce privada e é independente dos favoritos e de "Quero assistir".
public sealed class MovieList
{
    private readonly List<MovieListItem> _items = [];
    private MovieList() { }
    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string Name { get; private set; } = "";
    public bool IsPublic { get; private set; }
    public void SetVisibility(bool isPublic) => IsPublic = isPublic;

    public IReadOnlyCollection<MovieListItem> Items => _items;
    public long OrderVersion { get; private set; }

    public static MovieList Create(Guid userId, string name)
    {
        var list = new MovieList { Id = Guid.NewGuid(), UserId = userId };
        list.Rename(name);
        return list;
    }

    public MovieList CopyFor(Guid owner, string name)
    {
        if (!IsPublic || UserId == owner) throw new DomainValidationException("Escolha uma playlist pública de outra pessoa.");
        var copy = Create(owner, name);
        foreach (var entry in Items.OrderBy(i => i.Position))
            copy._items.Add(new MovieListItem(copy.Id, entry.MovieId, copy._items.Count));
        return copy;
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
        var entry = _items.SingleOrDefault(i => i.MovieId == movie.Id);
        if (include == (entry is not null)) return;
        if (include)
        {
            var position = _items.Count == 0 ? 0 : _items.Max(i => i.Position) + 1;
            _items.Add(new MovieListItem(Id, movie, position));
        }
        else _items.Remove(entry!);
        OrderVersion++;
    }

    // Ordenar não deve permitir adicionar, duplicar ou remover filmes.
    public void Reorder(IReadOnlyList<Guid> ids)
    {
        var byId = _items.ToDictionary(i => i.MovieId);
        if (ids.Count != byId.Count || !byId.Keys.ToHashSet().SetEquals(ids))
            throw new DomainValidationException("Informe cada filme da playlist uma única vez.");
        for (int i = 0; i < ids.Count; i++) byId[ids[i]].MoveTo(i);
        OrderVersion++;
    }
}

public sealed class MovieListItem
{
    private MovieListItem() { }
    internal MovieListItem(Guid listId, Guid movieId, int position)
    {
        MovieListId = listId;
        MovieId = movieId;
        Position = position;
    }
    internal MovieListItem(Guid listId, Movie movie, int position) : this(listId, movie.Id, position)
    {
        Movie = movie;
    }
    public Guid MovieListId { get; private set; }
    public Guid MovieId { get; private set; }
    public Movie Movie { get; private set; } = null!;
    public int Position { get; private set; }
    internal void MoveTo(int position) => Position = position;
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
