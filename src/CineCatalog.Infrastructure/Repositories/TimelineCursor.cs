using CineCatalog_API.Application.Exceptions;

namespace CineCatalog_API.Infrastructure.Repositories;

// A ordenação usa data imutável e ID como desempate; o cursor nunca substitui a autorização.
internal readonly record struct TimelineCursor(DateTime Date, Guid Id)
{
    public static string Encode(Guid scope, DateTime date, Guid id) => $"{scope:N}.{date.Ticks}.{id:N}";

    public static TimelineCursor? Read(Guid scope, string? token)
    {
        if (token is null) return null;
        if (token.Length <= 86 && token.Split('.') is [var source, var time, var key]
            && Guid.TryParseExact(source, "N", out var owner) && owner == scope
            && long.TryParse(time, out var ticks) && ticks > 0 && ticks <= DateTime.MaxValue.Ticks
            && Guid.TryParseExact(key, "N", out var id))
            return new(new DateTime(ticks, DateTimeKind.Utc), id);
        throw new BadRequestException("Cursor inválido para esta consulta.");
    }
}
