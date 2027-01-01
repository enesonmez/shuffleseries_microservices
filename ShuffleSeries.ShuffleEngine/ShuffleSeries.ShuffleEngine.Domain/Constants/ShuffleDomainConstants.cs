namespace ShuffleSeries.ShuffleEngine.Domain.Constants;

public static class ShuffleDomainConstants
{
    public const double SafetyNetMinRating = 7.5;
    public const int CooldownHours = 24;

    /// <summary>Redis keeps a sorted set of up to 128 entries packed: 6 KB per user. One entry more and it takes three times that.</summary>
    public const int MaxCooldownTitles = 128;

    public const int AffinityRetentionDays = 30;

    public const double DoubleThumbsUpBoost = 0.30;
    public const double LikedBoost = 0.10;
    public const double OnboardingBoost = 0.15;
    public const double DislikedPenalty = -0.50;

    public const double MinFeatureWeight = -0.80;
    public const double MaxFeatureWeight = 1.50;

    public const double RatingScoreWeight = 0.50;
    public const double PopularityScoreWeight = 0.30;
    public const double RecencyScoreWeight = 0.20;

    public const double RatingPriorMean = 6.5;
    public const int RatingPriorVotes = 2_000;

    // shortcut: selection constants were tuned on synthetic data, re-measure once the real catalog is loaded (Task 4.3)
    public const double SoftmaxTemperature = 0.5;
    public const double HiddenGemShare = 0.25;
    public const double HiddenGemMinRating = 7.0;
    public const int HiddenGemMaxVotes = 50_000;

    public const int RouletteMinMinutes = 20;
    public const int RouletteMaxMinutes = 45;
    public const double RouletteOffLengthFactor = 0.5;

    public const int MaxCardsPerRequest = 5;
}
