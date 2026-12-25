using ShuffleSeries.ShuffleEngine.Domain.Constants;
using ShuffleSeries.ShuffleEngine.Domain.Enums;
using ShuffleSeries.ShuffleEngine.Domain.Services;

namespace ShuffleSeries.ShuffleEngine.Domain.Models;

/// <summary>
/// The few fields the engine needs to filter and score a title. Card content stays in Redis until the title is drawn.
/// </summary>
public sealed record ShuffleCandidate(
    Guid Id,
    ShuffleMediaKind Kind,
    double BaseScore,
    double? ImdbRating,
    int? ImdbVotes,
    int? ReleaseYear,
    int? RuntimeMinutes,
    string? DirectorKey,
    ShuffleAvailability[] Availability,
    Guid[] MoodIds,
    Guid[] GenreIds,
    Guid? SeriesId = null,
    int SeriesPoolSize = 1)
{
    public bool IsSafetyNetEligible => BaseQualityScoreCalculator.IsSafetyNetEligible(ImdbRating, ImdbVotes);

    public bool IsHiddenGem =>
        ImdbVotes < ShuffleDomainConstants.HiddenGemMaxVotes &&
        BaseQualityScoreCalculator.CalculateWeightedRating(ImdbRating, ImdbVotes) >= ShuffleDomainConstants.HiddenGemMinRating;
}
