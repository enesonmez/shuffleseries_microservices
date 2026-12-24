using ShuffleSeries.ShuffleEngine.Domain.Enums;

namespace ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Responses;

public sealed record ShuffleCardResponse(
    Guid Id,
    ShuffleMediaKind Kind,
    string Title,
    string Overview,
    string? Tagline,
    string ResolvedLanguage,
    string PosterUrl,
    string? BackdropUrl,
    double? ImdbRating,
    int ReleaseYear,
    int? RuntimeMinutes,
    string? Director,
    IReadOnlyList<Guid> MoodIds,
    IReadOnlyList<Guid> GenreIds,
    IReadOnlyList<ShufflePlatformResponse> Platforms,
    ShuffleEpisodeInfoResponse? Episode);
