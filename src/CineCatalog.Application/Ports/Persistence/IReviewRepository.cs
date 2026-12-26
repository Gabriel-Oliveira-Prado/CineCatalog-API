using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Application.DTOs.Pagination;

namespace CineCatalog_API.Application.Ports;

/// <summary>Consultas de leitura. A escrita das avaliações acontece pelo agregado Movie.</summary>
public interface IReviewRepository
{
    Task<PagedResult<ReviewActivity>> GetActivityAsync(Guid userId, int page, int size);
    Task<Dictionary<Guid, int>> RatingsAsync(Guid userId, Guid[] movieIds);
}
