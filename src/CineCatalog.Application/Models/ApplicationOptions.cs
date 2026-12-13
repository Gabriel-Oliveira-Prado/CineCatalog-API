namespace CineCatalog_API.Application.Models;

public sealed class AuthSessionOptions
{
    public double RefreshTokenDurationDays { get; init; } = 30;
}

public sealed class CatalogSyncPolicy
{
    public int MaximumSearchImports { get; init; } = 20;
    public int MaximumTrendingImports { get; init; } = 12;
    public string DefaultWatchRegion { get; init; } = "BR";
}
