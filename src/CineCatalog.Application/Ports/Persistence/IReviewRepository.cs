using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.DTOs.Pagination;
using CineCatalog_API.Domain.Entities;

namespace CineCatalog_API.Application.Ports;

/// <summary>Consultas de leitura. A escrita das avaliações acontece pelo agregado Movie.</summary>
public interface IReviewRepository
{
    Task<PagedResult<ReviewActivity>> GetActivityAsync(Guid userId, int page, int size);
    Task<IReadOnlyList<Review>> GetByUserIdAsync(Guid userId);
    Task<Dictionary<Guid, int>> RatingsAsync(Guid userId, Guid[] movieIds);
}
