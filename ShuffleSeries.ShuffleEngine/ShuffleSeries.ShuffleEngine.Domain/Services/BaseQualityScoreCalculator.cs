using ShuffleSeries.ShuffleEngine.Domain.Constants;

namespace ShuffleSeries.ShuffleEngine.Domain.Services;

/// <summary>
/// Computes the deterministic PRD Section 6.2 Base Quality Score on a [0..10] scale:
/// (Vote-weighted IMDb * 0.5) + (Popularity * 0.3) + (Recency * 0.2).
/// </summary>
public static class BaseQualityScoreCalculator
{
    private const double DefaultUnratedImdb = 6.5;
    private const double UnknownPopularity = 5.0;
    private const double MaxLogVotes = 6.5; // log10(3,162,277) ~= 6.5 -> 10.0 popularity ceiling
    private const int ClassicFloorYear = 1970;

    public static double CalculateMediaScore(
        double? imdbRating,
        int? imdbVotes,
        int releaseYear,
        int currentYear)
    {
        var normalizedImdb = Math.Clamp(CalculateWeightedRating(imdbRating, imdbVotes) ?? DefaultUnratedImdb, 0.0, 10.0);

        var normalizedPopularity = imdbVotes is { } votes
            ? Math.Clamp((Math.Log10(Math.Max(0, votes) + 1.0) / MaxLogVotes) * 10.0, 0.0, 10.0)
            : UnknownPopularity;

        var normalizedRecency = CalculateRecencyComponent(releaseYear, currentYear);

        var rawScore = (normalizedImdb * ShuffleDomainConstants.ImdbScoreWeight)
                       + (normalizedPopularity * ShuffleDomainConstants.PopularityScoreWeight)
                       + (normalizedRecency * ShuffleDomainConstants.RecencyScoreWeight);

        return Math.Round(Math.Clamp(rawScore, 0.1, 10.0), 4);
    }

    public static double CalculateEpisodeScore(
        double? imdbRating,
        int releaseYear,
        int currentYear) =>
        CalculateMediaScore(imdbRating, imdbVotes: 25_000, releaseYear, currentYear);

    /// <summary>
    /// Bayesian average that pulls ratings with few votes toward the catalog mean, so 9.8 from 12 votes is not a masterpiece.
    /// Unknown vote counts keep the raw rating.
    /// </summary>
    public static double? CalculateWeightedRating(double? imdbRating, int? imdbVotes)
    {
        if (imdbRating is not { } rating || imdbVotes is not { } votes)
        {
            return imdbRating;
        }

        double safeVotes = Math.Max(0, votes);
        return ((safeVotes * rating) + (ShuffleDomainConstants.RatingPriorVotes * ShuffleDomainConstants.RatingPriorMean))
               / (safeVotes + ShuffleDomainConstants.RatingPriorVotes);
    }

    public static bool IsSafetyNetEligible(double? imdbRating, int? imdbVotes = null) =>
        CalculateWeightedRating(imdbRating, imdbVotes) >= ShuffleDomainConstants.SafetyNetMinImdbRating;

    private static double CalculateRecencyComponent(int releaseYear, int currentYear)
    {
        var effectiveCurrentYear = Math.Max(currentYear, ClassicFloorYear + 1);
        var clampedYear = Math.Clamp(releaseYear, ClassicFloorYear, effectiveCurrentYear);
        var span = (double)(effectiveCurrentYear - ClassicFloorYear);
        return Math.Clamp(((clampedYear - ClassicFloorYear) / span) * 10.0, 0.0, 10.0);
    }
}
