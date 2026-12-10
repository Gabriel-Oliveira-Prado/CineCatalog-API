using System.Text.Json;
using CineCatalog_API.Infrastructure.Data;
using Confluent.Kafka;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CineCatalog_API.Infrastructure.Messaging;

public sealed class MovieActivityPublisher(IServiceScopeFactory scopes, IConfiguration config, ILogger<MovieActivityPublisher> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var producer = new ProducerBuilder<string, string>(new ProducerConfig {
            BootstrapServers = config["Kafka:BootstrapServers"] ?? throw new InvalidOperationException("Configure Kafka:BootstrapServers."),
            EnableIdempotence = true, MessageTimeoutMs = 10000
        }).Build();
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<CineCatalogDbContext>();
                var batch = await db.ActivityOutbox.AsNoTracking().OrderBy(e => e.CreatedAt).ThenBy(e => e.Id).Take(50).ToListAsync(ct);
                foreach (var e in batch)
                {
                    await producer.ProduceAsync("cinecatalog.movie-activity.v1", new Message<string,string> {
                        Key = e.MovieId.ToString(), Value = JsonSerializer.Serialize(new { eventId = e.Id, movieId = e.MovieId, occurredAt = e.CreatedAt })
                    }, ct);
                    await db.ActivityOutbox.Where(x => x.Id == e.Id).ExecuteDeleteAsync(ct);
                }
                if (batch.Count > 0) continue;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            { log.LogWarning(ex, "Eventos de filmes pendentes; o envio será retomado."); }
            await Task.Delay(TimeSpan.FromSeconds(3), ct);
        }
    }
}
