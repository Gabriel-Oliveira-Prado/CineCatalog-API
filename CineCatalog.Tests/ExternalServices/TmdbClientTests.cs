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
                  "original_title": "Test Movie",
                  "popularity": 42.5,
                  "vote_count": 300,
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
        result[0].OriginalTitle.Should().Be("Test Movie");
        result[0].VoteCount.Should().Be(300);
        result[0].Popularity.Should().Be(42.5);
        result[0].PosterUrl.Should().Be("https://image.tmdb.org/t/p/w500/poster.jpg");
    }

    [Fact]
    public async Task Franquia_ordena_por_data_remove_duplicatas_e_deixa_sem_data_no_fim()
    {
        var handler = new StubHttpMessageHandler((request, _) => Task.FromResult(JsonResponse(
            request.RequestUri!.AbsolutePath.EndsWith("/collection/42")
                ? """{"name":"Saga","parts":[{"id":3,"title":"Futuro"},{"id":2,"title":"Dois","release_date":"2001-06-05"},{"id":1,"title":"Um","release_date":"2001-01-01"},{"id":1,"title":"Um"}]}"""
                : """{"belongs_to_collection":{"id":42}}""")));
        using var provider = CreateProvider(handler);
        var series = await provider.GetRequiredService<IExternalMovieCatalog>().GetSeriesAsync(2, default);
        series!.Parts.Select(m => m.Id).Should().Equal(1, 2, 3);
    }

    [Fact]
    public async Task SearchAsync_Consulta_no_maximo_duas_paginas()
    {
        var handler = new StubHttpMessageHandler((request, _) => Task.FromResult(JsonResponse(
            request.RequestUri!.Query.Contains("page=2")
                ? """{"total_pages":4,"results":[{"id":3,"title":"Filme 3"}]}"""
                : """{"total_pages":4,"results":[{"id":1,"title":"Filme"}]}""")));
        using var provider = CreateProvider(handler);
        var result = await provider.GetRequiredService<IExternalMovieCatalog>().SearchAsync("filme");
        result.Select(m => m.Id).Should().Equal(1, 3);
        handler.RequestCount.Should().Be(2);
    }

    [Fact]
    public async Task Detalhes_incluem_creditos_classificacao_e_trailer_em_uma_consulta()
    {
        var handler = new StubHttpMessageHandler((request, _) =>
        {
            Uri.UnescapeDataString(request.RequestUri!.Query).Should().Contain("append_to_response=credits,videos,release_dates");
            return Task.FromResult(JsonResponse("""
                {"id":3,"title":"Filme 3","overview":"Uma diretora volta para casa.","popularity":123.5,"credits":{"crew":[{"job":"Director","name":"Diretora"}]},
                 "videos":{"results":[{"site":"YouTube","type":"Trailer","key":"videoTeste"}]},
                 "release_dates":{"results":[{"iso_3166_1":"BR","release_dates":[{"certification":"14"}]}]}}
                """));
        });
        using var provider = CreateProvider(handler);
        var movie = await provider.GetRequiredService<IExternalMovieCatalog>().GetDetailsAsync(3);
        movie!.Director.Should().Be("Diretora");
        movie.Synopsis.Should().Be("Uma diretora volta para casa.");
        movie.Description.Should().Be(movie.Synopsis);
        movie.Popularity.Should().Be(123.5);
        movie.TrailerUrl.Should().EndWith("videoTeste");
        movie.Certification.Should().Be("14");
        handler.RequestCount.Should().Be(1);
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
