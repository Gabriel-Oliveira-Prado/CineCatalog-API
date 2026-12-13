using CineCatalog_API.Application.DTOs;

namespace CineCatalog_API.Application.Ports;

public interface IFilmPage
{
    Task<MovieDetailResponse> DetailsAsync(Guid id, CancellationToken ct);
    Task<List<ReviewResponse>> ReviewsAsync(Guid id, Guid? viewer, int page, CancellationToken ct);
}
