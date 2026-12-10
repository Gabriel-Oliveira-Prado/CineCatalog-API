using System.Text.Json;
using CineCatalog_API.Infrastructure.Data;
using CineCatalog_API.Infrastructure.Messaging;
using Confluent.Kafka;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CineCatalog.Tests.Integration;

public sealed class LocalKafkaFactAttribute : FactAttribute
{
    public LocalKafkaFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CINECATALOG_TEST_KAFKA")))
            Skip = "Requer um broker Kafka de teste dedicado.";
    }
}

public sealed class KafkaDeliveryTests
{
    [LocalKafkaFact]
    public async Task Publisher_DeliversMovieInvalidationToBroker_ThenRemovesPendingRow()
    {
        var broker = Environment.GetEnvironmentVariable("CINECATALOG_TEST_KAFKA")!;
        var cs = $"Data Source={Guid.NewGuid():N};Mode=Memory;Cache=Shared";
        await using var anchor = new SqliteConnection(cs);
        await anchor.OpenAsync();
        await using var services = new ServiceCollection().AddDbContext<CineCatalogDbContext>(o => o.UseSqlite(cs)).BuildServiceProvider();
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CineCatalogDbContext>();
        await db.Database.EnsureCreatedAsync();
        var entry = new MovieActivityOutbox { MovieId = Guid.NewGuid() };
        db.ActivityOutbox.Add(entry);
        await db.SaveChangesAsync();
        using var consumer = new ConsumerBuilder<string,string>(new ConsumerConfig {
            BootstrapServers = broker, GroupId = Guid.NewGuid().ToString(), AutoOffsetReset = AutoOffsetReset.Earliest
        }).Build();
        consumer.Subscribe("cinecatalog.movie-activity.v1");
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> { ["Kafka:BootstrapServers"] = broker }).Build();
        using var worker = new MovieActivityPublisher(services.GetRequiredService<IServiceScopeFactory>(), config, NullLogger<MovieActivityPublisher>.Instance);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        await worker.StartAsync(limit.Token);
        try
        {
            ConsumeResult<string,string> delivered;
            do { delivered = consumer.Consume(limit.Token); } while (delivered.Message.Key != entry.MovieId.ToString());
            using var body = JsonDocument.Parse(delivered.Message.Value);
            body.RootElement.GetProperty("eventId").GetGuid().Should().Be(entry.Id);
            while (await db.ActivityOutbox.AnyAsync(limit.Token)) await Task.Delay(100, limit.Token);
        }
        finally { await worker.StopAsync(CancellationToken.None); }
    }
}
