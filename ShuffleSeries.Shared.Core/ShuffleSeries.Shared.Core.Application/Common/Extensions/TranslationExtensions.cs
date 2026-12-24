using ShuffleSeries.Shared.Core.Domain.ValueObjects;

namespace ShuffleSeries.Shared.Core.Application.Common.Extensions;

public static class TranslationExtensions
{
    /// <summary>
    /// Picks a text from a language-to-text map. Same order as Catalog: requested language, Turkish, English, first available.
    /// </summary>
    /// <returns>The text and the language it is really in; <paramref name="fallback"/> when there is no text at all.</returns>
    public static (T Text, string Language) Localize<T>(
        this IReadOnlyDictionary<string, T> translations,
        string language,
        T fallback)
    {
        foreach (var candidate in (ReadOnlySpan<string>)[language, LanguageCode.Turkish.Value, LanguageCode.English.Value])
        {
            if (translations.TryGetValue(candidate, out var text))
            {
                return (text, candidate);
            }
        }

        var (firstLanguage, firstText) = translations.FirstOrDefault(KeyValuePair.Create(language, fallback));
        return (firstText, firstLanguage);
    }
}
