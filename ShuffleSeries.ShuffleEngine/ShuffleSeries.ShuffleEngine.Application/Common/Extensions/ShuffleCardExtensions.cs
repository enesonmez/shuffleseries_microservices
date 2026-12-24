using ShuffleSeries.Shared.Core.Domain.ValueObjects;
using ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Responses;
using ShuffleSeries.ShuffleEngine.Domain.Enums;
using ShuffleSeries.ShuffleEngine.Domain.Models;

namespace ShuffleSeries.ShuffleEngine.Application.Common.Extensions;

internal static class ShuffleCardExtensions
{
    public static ShuffleCardResponse ToCard(this ShuffleMediaSnapshot media, string language)
    {
        var (text, resolvedLanguage) = media.Translations.Localize(language);

        return new ShuffleCardResponse(
            media.Id,
            media.Kind,
            text.Title,
            text.Overview ?? string.Empty,
            text.Tagline,
            resolvedLanguage,
            media.PosterUrl,
            media.BackdropUrl,
            media.ImdbRating,
            media.ReleaseYear,
            media.RuntimeMinutes,
            media.Director,
            media.MoodIds,
            media.GenreIds,
            media.PlatformLinks.ToPlatforms(),
            Episode: null);
    }

    public static ShuffleCardResponse ToCard(this ShuffleEpisodeSnapshot episode, string language)
    {
        var (text, resolvedLanguage) = episode.Translations.Localize(language);
        var (seriesText, _) = episode.SeriesTranslations.Localize(language);

        return new ShuffleCardResponse(
            episode.EpisodeId,
            ShuffleMediaKind.StandaloneEpisode,
            text.Title,
            text.Overview ?? string.Empty,
            text.Tagline,
            resolvedLanguage,
            episode.SeriesPosterUrl,
            episode.ThumbnailUrl,
            episode.ImdbRating,
            episode.ReleaseYear,
            episode.RuntimeMinutes,
            Director: null,
            episode.MoodIds,
            episode.GenreIds,
            episode.PlatformLinks.ToPlatforms(),
            new ShuffleEpisodeInfoResponse(episode.SeriesId, seriesText.Title, episode.SeasonNumber, episode.EpisodeNumber));
    }

    // Same order as Catalog: requested language -> Turkish -> English -> first available
    private static (ShuffleLocalizedText Text, string Language) Localize(
        this IReadOnlyDictionary<string, ShuffleLocalizedText> translations,
        string language)
    {
        foreach (var candidate in (ReadOnlySpan<string>)[language, LanguageCode.Turkish.Value, LanguageCode.English.Value])
        {
            if (translations.TryGetValue(candidate, out var text))
            {
                return (text, candidate);
            }
        }

        return translations.Count > 0
            ? (translations.First().Value, translations.First().Key)
            : (new ShuffleLocalizedText(string.Empty, null), language);
    }

    private static List<ShufflePlatformResponse> ToPlatforms(this IReadOnlyList<ShufflePlatformDeepLink> links) =>
        [.. links.Select(l => new ShufflePlatformResponse(
            l.PlatformId,
            l.PlatformName,
            l.PlatformSlug,
            l.LogoUrl,
            l.WebUrl,
            l.AppSchemeUrl))];
}
