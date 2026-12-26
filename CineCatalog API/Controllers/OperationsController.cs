using CineCatalog_API.Application.Administration;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Application.Services;
using CineCatalog_API.Contracts.Operations;
using CineCatalog_API.Monitoring;
using Hangfire;
using Hangfire.Storage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CineCatalog_API.Controllers;

[ApiController, Authorize, RequiresScreen("admin"), Route("api/admin/operations")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OperationsController(ICatalogCache cache, RequestStats stats, IServiceMonitor monitor,
    AdminSession session, IModeration audit, IServiceProvider services) : ControllerBase
{
    // O painel só pode mostrar e disparar estas duas tarefas de manutenção do catálogo.
    private static bool Allowed(string? key) => key is "catalog-popular" or "catalog-index";
    private Task Log(string operation, CancellationToken ct) =>
        audit.LogAsync(session.ActorId!.Value, operation, ct);

    [HttpGet("health")]
    public Task<ServiceHealth[]> Health(CancellationToken ct) => monitor.CheckAsync(ct);

    [HttpGet("errors")]
    public RequestStats.Incident[] Errors() => stats.Errors();

    [HttpPost("errors/resolve")]
    public async Task<IActionResult> Resolve(ResolveIncidentRequest data, CancellationToken ct)
    {
        if (!stats.Resolve(data.Code, data.Route)) return NotFound();
        await Log($"Erro {data.Code} marcado como resolvido", ct);
        return NoContent();
    }

    /// <summary>Invalida o cache e informa separadamente se o agendador aceitou a sincronização.</summary>
    [HttpPost("refresh"), EnableRateLimiting("admin-maintenance")]
    public async Task<IActionResult> Refresh(CancellationToken ct)
    {
        cache.Refresh();
        var jobId = services.GetService<IBackgroundJobClient>()?
            .Enqueue<RefreshPopularCatalog>(job => job.RunAsync(CancellationToken.None));
        var queued = !string.IsNullOrEmpty(jobId);
        await Log(queued ? "Cache invalidado e sincronização enfileirada" : "Cache invalidado sem sincronização", ct);
        return Ok(new { invalidated = true, queued, jobId });
    }

    [HttpGet("jobs")]
    public IActionResult Jobs()
    {
        var storage = services.GetService<JobStorage>();
        if (storage == null) return Ok(Array.Empty<object>());
        using var connection = storage.GetConnection();
        var scheduled = connection.GetRecurringJobs().Where(job => Allowed(job.Id)).ToArray();
        if (scheduled.Length == 0) return Ok(Array.Empty<object>());

        // Uma leitura por janela, independentemente do número de tarefas.
        // O navegador recebe datas e IDs, nunca argumentos nem exceções do Hangfire.
        var monitoring = storage.GetMonitoringApi();
        var succeededJobs = monitoring.SucceededJobs(0, 50);
        var failedJobs = monitoring.FailedJobs(0, 50);
        var jobs = scheduled.Select(job => new
        {
            job.Id,
            job.LastExecution,
            job.NextExecution,
            job.LastJobState,
            recent = succeededJobs.Where(x => x.Value.Job?.Type == job.Job?.Type)
                .Take(5).Select(x => new { x.Key, x.Value.SucceededAt }),
            failures = failedJobs.Where(x => x.Value.Job?.Type == job.Job?.Type)
                .Take(5).Select(x => new { x.Key, x.Value.FailedAt })
        }).ToArray();
        return Ok(jobs);
    }

    [HttpPost("jobs/{key}"), EnableRateLimiting("admin-maintenance")]
    public async Task<IActionResult> Trigger(string key, CancellationToken ct)
    {
        var storage = services.GetService<JobStorage>();
        if (!Allowed(key) || storage == null) return NotFound();
        using var connection = storage.GetConnection();
        if (!connection.GetRecurringJobs().Any(j => j.Id == key)) return NotFound();
        services.GetRequiredService<IRecurringJobManager>().Trigger(key);
        await Log("Reprocessamento: " + key, ct);
        return Accepted();
    }
}
