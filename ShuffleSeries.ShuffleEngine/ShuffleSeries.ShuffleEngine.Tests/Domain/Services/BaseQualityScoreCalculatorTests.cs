using ShuffleSeries.ShuffleEngine.Domain.Services;

namespace ShuffleSeries.ShuffleEngine.Tests.Domain.Services;

public class BaseQualityScoreCalculatorTests
{
    [Fact]
    public void CalculateMediaScore_ForModernMasterpiece_ShouldReturnHighBoundedScore()
    {
        var score = BaseQualityScoreCalculator.CalculateMediaScore(
            imdbRating: 8.8,
            imdbVotes: 2_500_000,
            releaseYear: 2024,
            currentYear: 2026);

        score.Should().BeGreaterThan(8.5).And.BeLessThanOrEqualTo(10.0);
    }

    [Fact]
    public void CalculateMediaScore_WhenUnratedAndZeroVotes_ShouldFallbackDeterministically()
    {
        var score = BaseQualityScoreCalculator.CalculateMediaScore(
            imdbRating: null,
            imdbVotes: 0,
            releaseYear: 1995,
            currentYear: 2026);

        score.Should().BeGreaterThan(0.1).And.BeLessThan(10.0);
    }

    [Fact]
    public void CalculateEpisodeScore_ShouldProduceValidPositiveScore()
    {
        var score = BaseQualityScoreCalculator.CalculateEpisodeScore(8.6, 2016, 2026);
        score.Should().BeGreaterThan(7.0).And.BeLessThanOrEqualTo(10.0);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(7.49, false)]
    [InlineData(7.50, true)]
    [InlineData(8.80, true)]
    public void IsSafetyNetEligible_ShouldEnforceSevenPointFiveThreshold(double? rating, bool expected) =>
        BaseQualityScoreCalculator.IsSafetyNetEligible(rating).Should().Be(expected);

    [Theory]
    [InlineData(9.8, 12, 6.52)]
    [InlineData(8.0, 2_000, 7.25)]
    [InlineData(8.0, 2_000_000, 8.0)]
    public void CalculateWeightedRating_ShouldPullRatingsWithFewVotesTowardTheMean(double rating, int votes, double expected) =>
        BaseQualityScoreCalculator.CalculateWeightedRating(rating, votes).Should().BeApproximately(expected, 0.01);

    [Fact]
    public void CalculateWeightedRating_WhenVotesAreUnknown_ShouldKeepTheRawRating()
    {
        BaseQualityScoreCalculator.CalculateWeightedRating(8.6, null).Should().Be(8.6);
        BaseQualityScoreCalculator.CalculateWeightedRating(null, 500).Should().BeNull();
    }

    [Fact]
    public void CalculateMediaScore_ShouldNotRankZeroVotesAboveAHundredVotes() =>
        BaseQualityScoreCalculator.CalculateMediaScore(6.5, 0, 2020, 2026)
            .Should().BeLessThan(BaseQualityScoreCalculator.CalculateMediaScore(6.5, 100, 2020, 2026));
}
