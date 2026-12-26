namespace CineCatalog_API.Application.Ports;

/// <summary>Quantidade de avaliações e cadastros em um dia UTC.</summary>
public sealed record ActivityDay(DateTime Date, int Reviews, int Accounts);
