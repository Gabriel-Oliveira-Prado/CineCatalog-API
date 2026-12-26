namespace CineCatalog_API.Application.Models;

/// <summary>Limites de importação e região padrão das ofertas de streaming.</summary>
public sealed class CatalogSyncPolicy
{
    public int MaximumSearchImports { get; init; } = 20;
    public int MaximumTrendingImports { get; init; } = 12;
    public string DefaultWatchRegion { get; init; } = "BR";
}
