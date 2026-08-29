using System.Collections.ObjectModel;
using CineCatalog_API.Domain.Exceptions;

namespace CineCatalog_API.Domain.Entities;

public sealed class Genre
{
    private readonly List<Movie> _movies = new();
    private readonly ReadOnlyCollection<Movie> _moviesView;

    private Genre()
    {
        _moviesView = _movies.AsReadOnly();
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public IReadOnlyCollection<Movie> Movies => _moviesView;

    public static Genre Create(Guid id, string name)
    {
        if (id == Guid.Empty)
        {
            throw new DomainValidationException("O identificador do gênero é obrigatório.");
        }

        return new Genre { Id = id, Name = NormalizeName(name) };
    }

    public void Rename(string name)
    {
        Name = NormalizeName(name);
    }

    private static string NormalizeName(string? name)
    {
        var normalized = name?.Trim() ?? string.Empty;
        if (normalized.Length < 3 || normalized.Length > 50)
        {
            throw new DomainValidationException("O nome do gênero deve ter entre 3 e 50 caracteres.");
        }

        return normalized;
    }
}
