using CineCatalog_API.Application.DTOs;

namespace CineCatalog_API.Application.Ports;

public record ReviewPage(IReadOnlyList<ReviewResponse> Items, string? NextCursor, ReviewResponse? ViewerReview);

public interface IFilmPage
{
    Task<MovieDetailResponse> DetailsAsync(Guid id, CancellationToken ct);
    Task<ReviewResponse> ConversationAsync(Guid id, Guid review, CancellationToken ct);
    Task<ReviewPage> ReviewsAsync(Guid id, Guid? viewer, string? cursor, CancellationToken ct);
}
