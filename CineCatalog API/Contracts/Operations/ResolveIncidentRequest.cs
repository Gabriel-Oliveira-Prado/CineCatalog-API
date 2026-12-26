using System.ComponentModel.DataAnnotations;

namespace CineCatalog_API.Contracts.Operations;

/// <summary>Identifica o grupo de falhas pelo código HTTP e pela rota registrada no monitoramento.</summary>
public sealed record ResolveIncidentRequest(
    int Code,
    [Required, MaxLength(300)] string Route);
