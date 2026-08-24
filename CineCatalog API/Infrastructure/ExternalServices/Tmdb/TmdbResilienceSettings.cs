namespace CineCatalog_API.Infrastructure.ExternalServices.Tmdb;

public sealed class TmdbResilienceSettings
{
    public const string SectionName = "Tmdb:Resilience";

    public int TimeoutSeconds { get; set; } = 5;
    public double FailureRatio { get; set; } = 0.5;
    public int SamplingDurationSeconds { get; set; } = 30;
    public int MinimumThroughput { get; set; } = 4;
    public int BreakDurationSeconds { get; set; } = 30;
}
