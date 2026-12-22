using CineCatalog_API.Domain.Entities;

namespace CineCatalog_API.Application.Ports;

/// <summary>Consulta os gêneros usados para montar os metadados do filme.</summary>
public interface IGenreRepository
{
    Task<Genre?> GetByIdAsync(Guid id);
    Task<Genre?> GetByNameAsync(string name);
    Task<IReadOnlyList<Genre>> GetAllAsync();
    Task<bool> IsOnlyGenreForAnyMovieAsync(Guid genreId);
    Task AddAsync(Genre genre);
    void Remove(Genre genre);
}
