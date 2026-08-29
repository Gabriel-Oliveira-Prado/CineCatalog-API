using System.Diagnostics;
using System.Net;
using System.Text;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Infrastructure.ExternalServices.Tmdb;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CineCatalog.Tests.ExternalServices;

public sealed class TmdbClientTests
{
    [Fact]
    public async Task SearchAsync_ShouldDeserializeSnakeCaseJson_AndMapToProviderNeutralReference()
    {
        var handler = new StubHttpMessageHandler((_, _) => Task.FromResult(JsonResponse(
            """
            {
              "results": [
                {
                  "id": 42,
                  "title": "Filme de teste",
                  "release_date": "2026-01-02",
                  "poster_path": "/poster.jpg",
                  "backdrop_path": "/backdrop.jpg",
                  "overview": "Resumo"
                }
              ]
            }
            """)));

        using var provider = CreateProvider(handler);
        var client = provider.GetRequiredService<IExternalMovieCatalog>();

        var result = await client.SearchAsync("filme & teste");

        result.Should().ContainSingle();
        result[0].Id.Should().Be(42);
        result[0].Title.Should().Be("Filme de teste");
        result[0].PosterUrl.Should().Be("https://image.tmdb.org/t/p/w500/poster.jpg");
    }

    [Fact]
    public async Task SearchAsync_ShouldReturnFallback_WhenTmdbReturnsServerError()
    {
        var handler = new StubHttpMessageHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));

        using var provider = CreateProvider(handler);
        var client = provider.GetRequiredService<IExternalMovieCatalog>();

        var result = await client.SearchAsync("indisponivel");

        result.Should().BeEmpty();
        handler.RequestCount.Should().Be(1);
    }

    [Fact]
    public async Task SearchAsync_ShouldOpenCircuit_AfterConfiguredFailures()
    {
        var handler = new StubHttpMessageHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.InternalServerError)));
        var resilience = new TmdbResilienceSettings
        {
            TimeoutSeconds = 1,
            FailureRatio = 0.5,
            SamplingDurationSeconds = 10,
            MinimumThroughput = 2,
            BreakDurationSeconds = 30
        };

        using var provider = CreateProvider(handler, resilience);
        var client = provider.GetRequiredService<IExternalMovieCatalog>();

        (await client.SearchAsync("falha-1")).Should().BeEmpty();
        (await client.SearchAsync("falha-2")).Should().BeEmpty();
        (await client.SearchAsync("circuito-aberto")).Should().BeEmpty();

        handler.RequestCount.Should().Be(2, "a terceira chamada deve ser bloqueada pelo circuit breaker");
    }

    [Fact]
    public async Task SearchAsync_ShouldApplyTimeout_AndReturnFallback()
    {
        var handler = new StubHttpMessageHandler(async (_, cancellationToken) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(10), cancellationToken);
            return JsonResponse("{\"results\":[]}");
        });
        var resilience = new TmdbResilienceSettings
        {
            TimeoutSeconds = 1,
            SamplingDurationSeconds = 10,
            MinimumThroughput = 2
        };

        using var provider = CreateProvider(handler, resilience);
        var client = provider.GetRequiredService<IExternalMovieCatalog>();
        var stopwatch = Stopwatch.StartNew();

        var result = await client.SearchAsync("lento");

        stopwatch.Stop();
        result.Should().BeEmpty();
        stopwatch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(4));
    }

    private static ServiceProvider CreateProvider(
        HttpMessageHandler handler,
        TmdbResilienceSettings? resilience = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.Configure<TmdbSettings>(settings =>
        {
            settings.ApiKey = "test-key";
            settings.BaseUrl = "https://tmdb.test/3";
        });
        services
            .AddHttpClient<IExternalMovieCatalog, TmdbClient>()
            .ConfigurePrimaryHttpMessageHandler(() => handler)
            .AddTmdbResilienceHandler(resilience ?? new TmdbResilienceSettings());

        return services.BuildServiceProvider();
    }

    private static HttpResponseMessage JsonResponse(string json)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
    }

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responseFactory)
        : HttpMessageHandler
    {
        private int _requestCount;

        public int RequestCount => _requestCount;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _requestCount);
            return responseFactory(request, cancellationToken);
        }
    }
}
