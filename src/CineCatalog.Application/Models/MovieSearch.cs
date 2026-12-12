using System.Globalization;
using System.Text;
using CineCatalog_API.Application.Ports;

namespace CineCatalog_API.Application.Models;

public static class MovieSearch
{
    // A mesma chave usada no filtro SQL permite pesquisar "Homem-Aranha" sem o hífen.
    public static string TitleKey(string title) => string.Concat(title.ToLowerInvariant().Normalize(NormalizationForm.FormD)
        .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark
            && !char.IsWhiteSpace(c) && c is not ('-' or '–' or '—' or ':' or '.')));

    // A popularidade capta o interesse recente; o volume de votos também dá peso aos clássicos.
    // A escala logarítmica limita picos, e a nota média não é usada como sinônimo de fama.
    public static double Score(ExternalMovieReference item, string term)
    {
        var title = TitleKey(item.Title);
        var original = TitleKey(item.OriginalTitle ?? string.Empty);
        var match = title.Contains(term, StringComparison.Ordinal) ? title : original;
        if (!match.Contains(term, StringComparison.Ordinal)) return 0;

        var popularity = 0.45 * Math.Log(1 + Math.Max(0, item.Popularity))
            + 0.55 * Math.Log(1d + Math.Max(0, item.VoteCount));
        if (title == term) return 100 + popularity;
        // Um título original exato pode ganhar subtítulo em português (ex.: Toy Story).
        if (original == term) return 3.5 + popularity;
        if (!match.StartsWith(term, StringComparison.Ordinal)) return 1 + popularity;
        var suffix = match[term.Length..];
        var sequel = suffix.Length <= 4 && (suffix.All(char.IsDigit) || suffix.All(c => c is 'i' or 'v' or 'x'));
        return (sequel ? 2.5 : 1.2) + popularity;
    }
}
