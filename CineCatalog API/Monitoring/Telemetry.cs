using System.Diagnostics;
using OpenTelemetry;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace CineCatalog_API.Monitoring;

public static class Telemetry
{
    public static void AddCatalogTracing(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOpenTelemetry().ConfigureResource(r => r.AddService("CineCatalog.API"))
            .WithTracing(tracing =>
            {
                tracing.AddAspNetCoreInstrumentation().AddHttpClientInstrumentation()
                    .AddProcessor(new PublicTrace());
                // Sem um coletor explicitamente configurado, nenhum rastreamento sai do processo.
                if (!string.IsNullOrWhiteSpace(configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
                    tracing.AddOtlpExporter();
            });
    }

    private sealed class PublicTrace : BaseProcessor<Activity>
    {
        public override void OnEnd(Activity activity)
        {
            foreach (var key in activity.TagObjects.Select(t => t.Key).ToArray())
                if (key is not ("http.request.method" or "http.route" or "http.response.status_code"
                    or "server.address" or "network.protocol.version" or "error.type"))
                    activity.SetTag(key,null);
            if (activity.Status == ActivityStatusCode.Error) activity.SetStatus(ActivityStatusCode.Error);
        }
    }
}
