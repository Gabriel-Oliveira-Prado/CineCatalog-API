namespace CineCatalog_API.Application.Ports;

/// <summary>Contadores do painel e série diária da última semana, sem dados individuais.</summary>
public sealed record AdminOverview(
    int Accounts,
    int Suspended,
    int Movies,
    int Comments,
    int Pending,
    DateTime? LastRefresh,
    IReadOnlyList<ActivityDay> Week);
