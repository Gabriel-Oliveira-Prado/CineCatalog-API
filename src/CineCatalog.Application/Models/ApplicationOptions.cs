namespace CineCatalog_API.Application.Models;

public sealed class AuthSessionOptions
{
    public double RefreshTokenDurationDays { get; init; } = 7;
}

public sealed class CatalogSyncPolicy
{
    public int MinimumLocalResults { get; init; } = 5;
    public int MaximumSearchImports { get; init; } = 10;
    public int MaximumTrendingImports { get; init; } = 12;
    public string DefaultWatchRegion { get; init; } = "BR";
}
