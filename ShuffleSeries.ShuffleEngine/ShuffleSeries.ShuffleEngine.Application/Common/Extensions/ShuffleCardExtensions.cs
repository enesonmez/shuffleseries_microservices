using ShuffleSeries.Shared.Core.Application.Common.Extensions;
using ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Responses;
using ShuffleSeries.ShuffleEngine.Domain.Enums;
using ShuffleSeries.ShuffleEngine.Domain.Models;

namespace ShuffleSeries.ShuffleEngine.Application.Common.Extensions;

internal static class ShuffleCardExtensions
{
    private static readonly ShuffleLocalizedText _untitled = new(string.Empty, null);

    public static ShuffleCardResponse ToCard(this ShuffleMediaSnapshot media, string language, string countryCode)
    {
        var (text, resolvedLanguage) = media.Translations.Localize(language, _untitled);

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
            media.PlatformLinks.ToPlatforms(countryCode),
            Episode: null);
    }

    public static ShuffleCardResponse ToCard(this ShuffleEpisodeSnapshot episode, string language, string countryCode)
    {
        var (text, resolvedLanguage) = episode.Translations.Localize(language, _untitled);
        var (seriesText, _) = episode.SeriesTranslations.Localize(language, _untitled);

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
            episode.PlatformLinks.ToPlatforms(countryCode),
            new ShuffleEpisodeInfoResponse(episode.SeriesId, seriesText.Title, episode.SeasonNumber, episode.EpisodeNumber));
    }

    private static List<ShufflePlatformResponse> ToPlatforms(this IReadOnlyList<ShufflePlatformDeepLink> links, string countryCode) =>
        [.. links.Where(l => l.CountryCode == countryCode).Select(l => new ShufflePlatformResponse(
            l.PlatformId,
            l.PlatformName,
            l.PlatformSlug,
            l.LogoUrl,
            l.WebUrl,
            l.AppSchemeUrl))];
}
