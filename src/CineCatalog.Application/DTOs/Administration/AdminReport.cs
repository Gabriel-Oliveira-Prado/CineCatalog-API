namespace CineCatalog_API.Application.DTOs.Administration;

/// <summary>Denúncia para decisão de moderação. A identidade do denunciante não faz parte da resposta.</summary>
public sealed record AdminReport(
    Guid Id,
    string Title,
    string Text,
    bool Active,
    Guid ReviewId,
    string Reason,
    DateTime Date,
    string Image,
    Guid TargetId)
{
    public string Label => Active ? "Pendente" : "Encerrada";
}
