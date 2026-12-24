using ShuffleSeries.Shared.Core.Domain.Enums;
using ShuffleSeries.ShuffleEngine.Domain.Constants;

namespace ShuffleSeries.ShuffleEngine.Domain.Models;

/// <summary>
/// Represents a user's behavioral affinity feature vector stored in Redis (`shuffle:user:{userId}:affinity`).
/// Encapsulates mood, genre, director, and onboarding weights per PRD Section 6.2 &amp; 6.4.
/// </summary>
public sealed record UserFeatureVector(
    Guid UserId,
    IReadOnlyDictionary<Guid, double> MoodWeights,
    IReadOnlyDictionary<Guid, double> GenreWeights,
    IReadOnlyDictionary<string, double> DirectorWeights,
    IReadOnlySet<Guid> OnboardingMoodIds,
    DateTime UpdatedAtUtc)
{
    public static UserFeatureVector Empty(Guid userId, DateTime utcNow) =>
        new(
            userId,
            new Dictionary<Guid, double>(),
            new Dictionary<Guid, double>(),
            new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase),
            new HashSet<Guid>(),
            utcNow);

    public static double GetRatingDelta(MediaRatingTier tier) => tier switch
    {
        MediaRatingTier.DoubleThumbsUp => ShuffleDomainConstants.DoubleThumbsUpBoost,
        MediaRatingTier.Liked => ShuffleDomainConstants.LikedBoost,
        MediaRatingTier.Disliked => ShuffleDomainConstants.DislikedPenalty,
        _ => 0.0
    };

    public static string NormalizeDirectorKey(string director) =>
        director.Trim().ToLowerInvariant();

    public static double ClampWeight(double value) =>
        Math.Round(Math.Clamp(value, ShuffleDomainConstants.MinFeatureWeight, ShuffleDomainConstants.MaxFeatureWeight), 4);

    public bool HasRatings => MoodWeights.Count > 0 || GenreWeights.Count > 0 || DirectorWeights.Count > 0;

    /// <summary>
    /// How much more (or less) likely this user should see a title, per PRD Section 6.2: 1 + average feature weight + onboarding boost.
    /// Features the user never rated count as 0, so one dislike does not suppress a whole genre.
    /// Always positive because weights are clamped at <see cref="ShuffleDomainConstants.MinFeatureWeight"/>.
    /// </summary>
    public double CalculateSuitabilityMultiplier(
        ReadOnlySpan<Guid> moodIds,
        ReadOnlySpan<Guid> genreIds,
        string? director)
    {
        var hasDirector = !string.IsNullOrWhiteSpace(director);
        var featureCount = moodIds.Length + genreIds.Length + (hasDirector ? 1 : 0);
        if (featureCount == 0)
        {
            return 1.0;
        }

        var totalWeight = 0.0;
        var matchesOnboarding = false;

        foreach (var moodId in moodIds)
        {
            totalWeight += MoodWeights.GetValueOrDefault(moodId);
            matchesOnboarding |= OnboardingMoodIds.Contains(moodId);
        }

        foreach (var genreId in genreIds)
        {
            totalWeight += GenreWeights.GetValueOrDefault(genreId);
        }

        if (hasDirector)
        {
            totalWeight += DirectorWeights.GetValueOrDefault(NormalizeDirectorKey(director!));
        }

        return 1.0 + (totalWeight / featureCount) + (matchesOnboarding ? ShuffleDomainConstants.OnboardingBoost : 0.0);
    }
}
