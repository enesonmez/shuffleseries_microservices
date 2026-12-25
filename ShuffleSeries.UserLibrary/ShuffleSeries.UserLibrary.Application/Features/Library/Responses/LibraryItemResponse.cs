using ShuffleSeries.Shared.Core.Application.Common.Extensions;
using ShuffleSeries.UserLibrary.Domain.Enums;
using ShuffleSeries.UserLibrary.Domain.Repositories;

namespace ShuffleSeries.UserLibrary.Application.Features.Library.Responses;

/// <summary>
/// A row of the watchlist or of the watched list. <c>BackdropUrl</c> is the landscape image (for an episode its own still)
/// and can be missing. <c>MoodId</c> is the mood the user was browsing when they added the title, when it is known.
/// <c>Platforms</c> is empty when the title cannot be watched in the requested country; the row stays in the list.
/// </summary>
public sealed record LibraryItemResponse(
    Guid MediaId,
    LibraryMediaKind Kind,
    string Title,
    string ResolvedLanguage,
    string PosterUrl,
    string? BackdropUrl,
    int ReleaseYear,
    int? RuntimeMinutes,
    Guid? MoodId,
    IReadOnlyList<Guid> MoodIds,
    IReadOnlyList<Guid> GenreIds,
    IReadOnlyList<LibraryPlatformResponse> Platforms,
    LibraryEpisodeInfoResponse? Episode,
    DateTime ListedAtUtc)
{
    public static LibraryItemResponse FromEntry(LibraryEntry entry, string language, string countryCode)
    {
        var (item, media) = entry;
        var details = media.Details;
        var (title, resolvedLanguage) = details.Titles.Localize(language, string.Empty);

        return new LibraryItemResponse(
            media.Id,
            media.Kind,
            title,
            resolvedLanguage,
            details.PosterUrl,
            details.BackdropUrl,
            details.ReleaseYear,
            details.RuntimeMinutes,
            item.MoodId,
            details.MoodIds,
            details.GenreIds,
            [.. details.Platforms.Where(p => p.CountryCode == countryCode).Select(p => new LibraryPlatformResponse(p.PlatformId, p.WebUrl, p.AppSchemeUrl))],
            details.Episode is { } episode && media.SeriesId is { } seriesId
                ? new LibraryEpisodeInfoResponse(
                    seriesId,
                    episode.SeriesTitles.Localize(language, string.Empty).Text,
                    episode.SeasonNumber,
                    episode.EpisodeNumber)
                : null,
            item.ListedAtUtc);
    }
}
