namespace ShuffleSeries.ShuffleEngine.Domain.Models;

/// <summary>Hard filters of PRD Section 6.2, stage 1. Empty platforms and null values mean "any", but the title must be watchable in the country.</summary>
public sealed record ShuffleFilter(
    string CountryCode,
    Guid[] PlatformIds,
    IReadOnlySet<Guid> ExcludedIds,
    Guid? MoodId = null,
    int? Year = null,
    double? MinRating = null,
    Guid? SeriesId = null,
    bool SafetyNetOnly = false)
{
    public bool Matches(ShuffleCandidate candidate) =>
        (SeriesId is null || candidate.SeriesId == SeriesId) &&
        (Year is null || candidate.ReleaseYear == Year) &&
        (MinRating is null || candidate.ImdbRating >= MinRating) &&
        (MoodId is not { } moodId || candidate.MoodIds.Contains(moodId)) &&
        IsWatchable(candidate) &&
        (!SafetyNetOnly || candidate.IsSafetyNetEligible) &&
        !ExcludedIds.Contains(candidate.Id);

    // shortcut: walks the links of every country, 1.5 ms for 20,000 titles in 4 countries. Group the index by country before
    // serving about 30 (Task 4.3).
    private bool IsWatchable(ShuffleCandidate candidate)
    {
        foreach (var (countryCode, platformId) in candidate.Availability)
        {
            if (countryCode == CountryCode && (PlatformIds.Length == 0 || PlatformIds.Contains(platformId)))
            {
                return true;
            }
        }

        return false;
    }
}
