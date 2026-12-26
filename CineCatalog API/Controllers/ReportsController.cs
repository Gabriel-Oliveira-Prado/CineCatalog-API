using System.Security.Claims;
using CineCatalog_API.Application.DTOs.Administration;
using CineCatalog_API.Application.Ports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CineCatalog_API.Controllers;

/// <summary>Permite ao usuário denunciar um comentário sem acesso ao painel de moderação.</summary>
[ApiController, Authorize, Route("api/reports")]
public sealed class ReportsController(IModeration service) : ControllerBase
{
    [HttpPost("{review:guid}")]
    public Task Submit(Guid review, ReportReviewRequest request, CancellationToken ct) =>
        service.ReportAsync(Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), review, request.Reason, ct);
}
