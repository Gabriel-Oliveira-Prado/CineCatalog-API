using System.Net;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Polly;
using Polly.CircuitBreaker;
using Polly.Fallback;
using Polly.Timeout;

namespace CineCatalog_API.Infrastructure.ExternalServices.Tmdb;

public static class TmdbHttpClientBuilderExtensions
{
    internal const string FallbackHeaderName = "X-CineCatalog-TMDb-Fallback";

    public static IHttpClientBuilder AddTmdbResilienceHandler(
        this IHttpClientBuilder builder,
        TmdbResilienceSettings settings)
    {
        var timeout = TimeSpan.FromSeconds(Math.Max(1, settings.TimeoutSeconds));
        var failureRatio = Math.Clamp(settings.FailureRatio, 0.01, 1);
        var samplingDuration = TimeSpan.FromSeconds(Math.Max(2, settings.SamplingDurationSeconds));
        var minimumThroughput = Math.Max(2, settings.MinimumThroughput);
        var breakDuration = TimeSpan.FromSeconds(Math.Max(1, settings.BreakDurationSeconds));

        builder.AddResilienceHandler("tmdb", pipeline =>
        {
            pipeline
                .AddFallback(new FallbackStrategyOptions<HttpResponseMessage>
                {
                    ShouldHandle = CreateTransientFailurePredicate(),
                    FallbackAction = static arguments =>
                    {
                        arguments.Outcome.Result?.Dispose();
                        var response = new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                        {
                            ReasonPhrase = "TMDb fallback",
                            Content = new StringContent("{}", Encoding.UTF8, "application/json")
                        };
                        response.Headers.TryAddWithoutValidation(FallbackHeaderName, "true");
                        return Outcome.FromResultAsValueTask(response);
                    }
                })
                .AddCircuitBreaker(new CircuitBreakerStrategyOptions<HttpResponseMessage>
                {
                    ShouldHandle = CreateTransientFailurePredicate(),
                    FailureRatio = failureRatio,
                    SamplingDuration = samplingDuration,
                    MinimumThroughput = minimumThroughput,
                    BreakDuration = breakDuration
                })
                .AddTimeout(timeout);
        });

        return builder;
    }

    private static PredicateBuilder<HttpResponseMessage> CreateTransientFailurePredicate()
    {
        return new PredicateBuilder<HttpResponseMessage>()
            .Handle<HttpRequestException>()
            .Handle<TimeoutRejectedException>()
            .Handle<BrokenCircuitException>()
            .HandleResult(static response =>
                response.StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests
                || (int)response.StatusCode >= 500);
    }
}
