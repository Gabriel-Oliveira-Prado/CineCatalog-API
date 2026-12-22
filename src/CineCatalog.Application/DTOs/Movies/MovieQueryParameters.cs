namespace CineCatalog_API.Application.DTOs;

/// <summary>Filtros, ordenação e página do catálogo. O tamanho da página fica entre 1 e 50 filmes.</summary>
public class MovieQueryParameters
{
    private const int MinPageSize = 1;
    private const int MaxPageSize = 50;
    private int _pageNumber = 1;
    private int _pageSize = 10;

    [System.ComponentModel.DataAnnotations.MaxLength(200, ErrorMessage = "Pesquise com até 200 caracteres.")]
    public string? Search { get; set; }
    [System.ComponentModel.DataAnnotations.Range(1, int.MaxValue)]
    public int? ProviderId { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(120)]
    public string? Genre { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(150)]
    public string? Director { get; set; }
    public int? ReleaseYear { get; set; }
    public double? MinRating { get; set; }
    [System.ComponentModel.DataAnnotations.Range(1, 6)]
    public int? Grade { get; set; }
    public int? MinDuration { get; set; }

    public int PageNumber
    {
        get => _pageNumber;
        set => _pageNumber = Math.Max(1, value);
    }

    public int PageSize
    {
        get => _pageSize;
        set => _pageSize = Math.Clamp(value, MinPageSize, MaxPageSize);
    }

    [System.ComponentModel.DataAnnotations.MaxLength(32)]
    public string? SortBy { get; set; }
    public bool IsDescending { get; set; } = false;
}
