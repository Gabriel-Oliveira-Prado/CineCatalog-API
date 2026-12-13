using System.Net.Http.Json;
using System.Text.Json;
using CineCatalog_API.Application.Ports;
using CineCatalog_API.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CineCatalog_API.Infrastructure.Repositories;

// O índice contém apenas dados públicos. SQL continua responsável pelos filtros e pela paginação.
public sealed class CatalogIndex(HttpClient http, CineCatalogDbContext db, ILogger<CatalogIndex> log) : ICatalogIndex
{
    private const string Endpoint = "indexes/movies";
    private record Hit(Guid Id);
    private record Results(Hit[] Hits);

    public async Task<Guid[]> SearchAsync(string query, CancellationToken ct)
    {
        if (http.BaseAddress == null || query.Length < 2) return [];
        using var timed = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timed.CancelAfter(TimeSpan.FromMilliseconds(450));
        try
        {
            using var response = await http.PostAsJsonAsync(Endpoint + "/search",
                new { q = query, limit = 50, attributesToRetrieve = new[] { "id" }, matchingStrategy = "all" }, timed.Token);
            response.EnsureSuccessStatusCode();
            var results = await response.Content.ReadFromJsonAsync<Results>(timed.Token);
            return results?.Hits.Select(h => h.Id).ToArray() ?? [];
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or OperationCanceledException or JsonException)
        {
            log.LogWarning("Índice indisponível; usando a pesquisa local.");
            return [];
        }
    }

    public async Task RefreshAsync(CancellationToken ct)
    {
        if (http.BaseAddress == null) return;
        // Enviar lotes pequenos evita materializar todas as sinopses e imagens.
        var movies = db.Movies.AsNoTracking().OrderBy(x => x.Id)
            .Select(x => new { x.Id, x.Title, x.Director, x.ReleaseYear, x.ReviewsCount });
        for (var offset = 0; ; offset += 500)
        {
            var batch = await movies.Skip(offset).Take(500).ToListAsync(ct);
            if (batch.Count == 0) break;
            using var pushed = await http.PostAsJsonAsync(Endpoint + "/documents?primaryKey=id", batch, ct);
            pushed.EnsureSuccessStatusCode();
            if (offset == 0)
            {
                using var settings = await http.PatchAsJsonAsync(Endpoint + "/settings", new
                {
                    searchableAttributes = new[] { "title", "director" },
                    rankingRules = new[] { "words", "typo", "proximity", "attribute", "sort", "exactness", "reviewsCount:desc" },
                    typoTolerance = new { enabled = true, minWordSizeForTypos = new { oneTypo = 4, twoTypos = 9 } }
                }, ct);
                settings.EnsureSuccessStatusCode();
            }
            if (batch.Count < 500) break;
        }
    }
}
