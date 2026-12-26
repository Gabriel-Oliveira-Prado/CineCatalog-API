namespace CineCatalog_API.Application.DTOs.Administration;

/// <summary>Registro da ação administrativa. Label identifica o autor e TargetId, o alvo da ação.</summary>
public sealed record AdminAuditEntry(
    Guid Id,
    string Title,
    string? Reason,
    DateTime Date,
    string Label,
    Guid TargetId);
