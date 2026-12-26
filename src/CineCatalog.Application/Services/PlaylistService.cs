using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;

namespace CineCatalog_API.Application.Services;

/// <summary>O titular vem da sessão. O cliente só escolhe o nome, o filme ou a playlist de origem.</summary>
public sealed class PlaylistService(IPlaylistRepository lists, IMovieRepository movies, IUnitOfWork unit)
{
    public async Task<Guid> CreateAsync(Guid owner, string name, Guid? firstMovie, CancellationToken ct)
    {
        var list = MovieList.Create(owner, name);
        if (firstMovie is Guid id)
        {
            var movie = await movies.GetByIdAsync(id) ?? throw new NotFoundException("Filme não encontrado.");
            list.SetMembership(movie, true);
        }

        // O primeiro filme e a playlist devem ser gravados juntos.
        return await SaveNewAsync(list, ct);
    }

    public async Task RenameAsync(Guid owner, Guid id, string name, CancellationToken ct)
    {
        var list = await lists.FindOwnedAsync(owner, id, ct) ?? throw new NotFoundException("Playlist não encontrada.");
        list.Rename(name);
        await EnsureAvailableAsync(list, ct);
        await unit.SaveChangesAsync(ct);
    }

    public async Task<Guid> CopyAsync(Guid owner, Guid sourceId, string name, CancellationToken ct)
    {
        var source = await lists.FindPublishedAsync(sourceId, ct)
            ?? throw new NotFoundException("Playlist pública não encontrada.");

        // O domínio cria um novo ID, conserva a ordem e inicia a cópia como privada.
        return await SaveNewAsync(source.CopyFor(owner, name), ct);
    }

    private async Task<Guid> SaveNewAsync(MovieList list, CancellationToken ct)
    {
        await EnsureAvailableAsync(list, ct);
        lists.Add(list);
        await unit.SaveChangesAsync(ct);
        return list.Id;
    }

    private async Task EnsureAvailableAsync(MovieList list, CancellationToken ct)
    {
        if (await lists.HasNameAsync(list.UserId, list.Id, list.Name, ct))
            throw new ConflictException("Você já tem uma playlist com esse nome.");
    }
}
