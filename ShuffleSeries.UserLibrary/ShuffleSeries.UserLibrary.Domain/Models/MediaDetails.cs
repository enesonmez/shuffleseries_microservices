namespace ShuffleSeries.UserLibrary.Domain.Models;

/// <summary>
/// What a list row shows about a title. Platforms, moods and genres are kept as identifiers: clients already have
/// their names from Catalog, so renaming one never makes a row stale.
/// </summary>
public sealed record MediaDetails(
    IReadOnlyDictionary<string, string> Titles,
    string PosterUrl,
    string? BackdropUrl,
    int ReleaseYear,
    int? RuntimeMinutes,
    IReadOnlyList<Guid> MoodIds,
    IReadOnlyList<Guid> GenreIds,
    IReadOnlyList<MediaPlatformLink> Platforms,
    MediaEpisodeDetails? Episode = null);
