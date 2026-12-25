using ShuffleSeries.ShuffleEngine.Domain.Enums;

namespace ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Queries.GetShuffleCards;

public sealed record GetShuffleCardsQuery(
    ShuffleMode Mode,
    Guid UserId,
    bool HasPremiumClaim,
    string Language,
    string Country,
    int Count,
    Guid[] PlatformIds,
    Guid[] ExcludeIds,
    Guid? MoodId = null,
    double? MinRating = null,
    int? Year = null,
    Guid? SeriesId = null);
