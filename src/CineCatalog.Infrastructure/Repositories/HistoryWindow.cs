using System.Globalization;
using CineCatalog_API.Application.Exceptions;
using CineCatalog_API.Application.Ports;
using Microsoft.EntityFrameworkCore;

namespace CineCatalog_API.Infrastructure.Repositories;

// Mesmo instante e mesmo grupo exigem um segundo critério de ordenação estável.
internal static class HistoryWindow
{
    private const int Size = 20;

    internal static async Task<HistoryPage> ReadAsync(IQueryable<HistoryItem> rows,
        string group, string? cursor, CancellationToken ct)
    {
        if (cursor is not null)
        {
            var parts = cursor.Split('.');
            if (parts.Length != 3 || parts[0] != group ||
                !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks) ||
                ticks > DateTime.MaxValue.Ticks || !Guid.TryParseExact(parts[2], "N", out var id))
                throw new BadRequestException("Cursor inválido para este histórico.");

            var at = new DateTime(ticks, DateTimeKind.Utc);
            rows = rows.Where(r => r.ActivityAt < at || (r.ActivityAt == at && r.Id.CompareTo(id) < 0));
        }

        // A linha extra indica continuação sem COUNT nem descarte de páginas anteriores.
        var items = await rows.OrderByDescending(r => r.ActivityAt).ThenByDescending(r => r.Id)
            .Take(Size + 1).ToListAsync(ct);
        if (items.Count <= Size) return new(items, null);
        items.RemoveAt(Size);
        var last = items[^1];
        return new(items, FormattableString.Invariant($"{group}.{last.ActivityAt.Ticks}.{last.Id:N}"));
    }
}
