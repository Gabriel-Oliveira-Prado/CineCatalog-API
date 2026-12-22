using CineCatalog_API.Application.DTOs;

namespace CineCatalog_API.Application.Ports;

/// <summary>Página de avaliações da comunidade. A primeira página também informa a avaliação do visitante, separada dos demais itens.</summary>
public record ReviewPage(IReadOnlyList<ReviewResponse> Items, string? NextCursor, ReviewResponse? ViewerReview);
