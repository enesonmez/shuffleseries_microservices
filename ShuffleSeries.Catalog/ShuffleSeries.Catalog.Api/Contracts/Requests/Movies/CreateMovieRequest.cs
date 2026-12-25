using ShuffleSeries.Catalog.Application.Common.Models;

namespace ShuffleSeries.Catalog.Api.Contracts.Requests.Movies;

public sealed record CreateMovieRequest(
    int TmdbId,
    string ImdbId,
    int ReleaseYear,
    int RuntimeMinutes,
    string PosterUrl,
    string? BackdropUrl,
    string LanguageCode,
    string Title,
    string Overview,
    string? Tagline = null,
    string? Director = null,
    double? Rating = null,
    int? VoteCount = null,
    IReadOnlyList<PlatformCountrySelection>? Platforms = null,
    IReadOnlyList<Guid>? MoodIds = null,
    IReadOnlyList<Guid>? GenreIds = null);
