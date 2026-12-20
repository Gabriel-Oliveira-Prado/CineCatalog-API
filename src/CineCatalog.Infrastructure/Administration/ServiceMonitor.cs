using System.Diagnostics;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Infrastructure.Data;
using Microsoft.Extensions.Configuration;

namespace CineCatalog_API.Infrastructure.Administration;

// As verificações não importam filmes nem devolvem os endereços e as respostas dos serviços.
public sealed class ServiceMonitor(CineCatalogDbContext db, IExternalMovieCatalog catalog,
    IConfiguration config, IHttpClientFactory clients) : IServiceMonitor
{
    public async Task<ServiceHealth[]> CheckAsync(CancellationToken ct)
    {
        async Task<ServiceHealth> Check(string name,Func<CancellationToken,Task<bool>> probe)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(3500);
            var timer = Stopwatch.StartNew();
            try
            {
                return new(name,await probe(timeout.Token) ? "Online" : "Indisponível",timer.ElapsedMilliseconds);
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            { return new(name, "Indisponível",timer.ElapsedMilliseconds); }
        }

        var meili = Uri.TryCreate(config["Search:Url"], UriKind.Absolute,out var uri)
            ? Check("Meilisearch",async token => {
                using var client = clients.CreateClient();
                using var response = await client.GetAsync(new Uri(uri,"health"),token);
                return response.IsSuccessStatusCode;
            }) : Task.FromResult(new ServiceHealth("Meilisearch","Desativado",0));
        return await Task.WhenAll(Task.FromResult(new ServiceHealth("API","Online",0)),
            Check("SQL Server",db.Database.CanConnectAsync),meili,
            Check("TMDB",async token => (await catalog.SuggestAsync("cinema",token)).Count > 0));
    }
}
