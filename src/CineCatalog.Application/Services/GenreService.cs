using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Interfaces;
using CineCatalog_API.Application.Mappings;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Domain.Entities;

namespace CineCatalog_API.Application.Services;

public sealed class GenreService : IGenreService
{
    private readonly IGenreRepository _genreRepository;
    private readonly IUnitOfWork _unitOfWork;

    public GenreService(IGenreRepository genreRepository, IUnitOfWork unitOfWork)
    {
        _genreRepository = genreRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<GenreResponse> CreateAsync(GenreCreateRequest request)
    {
        var normalizedName = request.Name.Trim();
        if (await _genreRepository.GetByNameAsync(normalizedName) is not null)
        {
            throw new ConflictException($"O gênero '{normalizedName}' já está cadastrado.");
        }

        var genre = Genre.Create(Guid.NewGuid(), normalizedName);
        await _genreRepository.AddAsync(genre);
        await _unitOfWork.SaveChangesAsync();
        return EntityMapper.ToResponse(genre);
    }

    public async Task<IEnumerable<GenreResponse>> GetAllAsync()
    {
        return (await _genreRepository.GetAllAsync()).Select(EntityMapper.ToResponse);
    }

    public async Task<GenreResponse> GetByIdAsync(Guid id)
    {
        return EntityMapper.ToResponse(await GetRequiredGenreAsync(id));
    }

    public async Task<GenreResponse> UpdateAsync(Guid id, GenreUpdateRequest request)
    {
        var genre = await GetRequiredGenreAsync(id);
        var normalizedName = request.Name.Trim();
        var duplicate = await _genreRepository.GetByNameAsync(normalizedName);
        if (duplicate is not null && duplicate.Id != id)
        {
            throw new ConflictException($"Já existe outro gênero cadastrado com o nome '{normalizedName}'.");
        }

        genre.Rename(normalizedName);
        await _unitOfWork.SaveChangesAsync();
        return EntityMapper.ToResponse(genre);
    }

    public async Task DeleteAsync(Guid id)
    {
        var genre = await GetRequiredGenreAsync(id);
        if (await _genreRepository.IsOnlyGenreForAnyMovieAsync(id))
        {
            throw new ConflictException(
                "O gênero não pode ser excluído porque é o único gênero de pelo menos um filme.");
        }

        _genreRepository.Remove(genre);
        await _unitOfWork.SaveChangesAsync();
    }

    private async Task<Genre> GetRequiredGenreAsync(Guid id)
    {
        return await _genreRepository.GetByIdAsync(id)
            ?? throw new NotFoundException("Gênero não encontrado.");
    }
}
