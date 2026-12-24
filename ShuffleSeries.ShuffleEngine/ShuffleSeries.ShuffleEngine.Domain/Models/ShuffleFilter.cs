namespace ShuffleSeries.ShuffleEngine.Domain.Models;

/// <summary>Hard filters of PRD Section 6.2, stage 1. Empty platforms and null values mean "any".</summary>
public sealed record ShuffleFilter(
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
        (PlatformIds.Length == 0 || candidate.PlatformIds.AsSpan().ContainsAny(PlatformIds)) &&
        (!SafetyNetOnly || candidate.IsSafetyNetEligible) &&
        !ExcludedIds.Contains(candidate.Id);
}
