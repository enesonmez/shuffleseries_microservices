using ShuffleSeries.Shared.Core.Domain.Enums;
using ShuffleSeries.ShuffleEngine.Domain.Constants;
using ShuffleSeries.ShuffleEngine.Domain.Models;

namespace ShuffleSeries.ShuffleEngine.Tests.Domain.Models;

public class UserFeatureVectorTests
{
    [Fact]
    public void GetRatingDelta_ShouldMatchPrdFeedbackWeights()
    {
        UserFeatureVector.GetRatingDelta(MediaRatingTier.DoubleThumbsUp).Should().Be(0.30);
        UserFeatureVector.GetRatingDelta(MediaRatingTier.Liked).Should().Be(0.10);
        UserFeatureVector.GetRatingDelta(MediaRatingTier.Disliked).Should().Be(-0.50);
    }

    [Fact]
    public void ClampWeight_ShouldEnforceBounds()
    {
        UserFeatureVector.ClampWeight(9.9).Should().Be(ShuffleDomainConstants.MaxFeatureWeight);
        UserFeatureVector.ClampWeight(-9.9).Should().Be(ShuffleDomainConstants.MinFeatureWeight);
    }

    [Fact]
    public void CalculateSuitabilityMultiplier_ShouldAverageTheWeightsOfAllFeatures()
    {
        var likedMood = Guid.NewGuid();
        var dislikedGenre = Guid.NewGuid();
        var onboardingMood = Guid.NewGuid();

        var vector = new UserFeatureVector(
            Guid.NewGuid(),
            new Dictionary<Guid, double> { [likedMood] = 0.30 },
            new Dictionary<Guid, double> { [dislikedGenre] = -0.50 },
            new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase) { ["christopher nolan"] = 0.30 },
            new HashSet<Guid> { onboardingMood },
            DateTime.UtcNow);

        // Every feature matches: the full PRD effect
        vector.CalculateSuitabilityMultiplier([likedMood], [], "Christopher Nolan").Should().BeApproximately(1.30, 1e-9);
        vector.CalculateSuitabilityMultiplier([], [dislikedGenre], null).Should().BeApproximately(0.50, 1e-9);
        vector.CalculateSuitabilityMultiplier([onboardingMood], [], null).Should().BeApproximately(1.15, 1e-9);

        // One disliked genre among four features does not halve the title
        vector.CalculateSuitabilityMultiplier([Guid.NewGuid(), Guid.NewGuid()], [dislikedGenre, Guid.NewGuid()], null)
            .Should().BeApproximately(0.875, 1e-9);
    }

    [Fact]
    public void CalculateSuitabilityMultiplier_WithoutFeaturesOrRatings_ShouldBeNeutral()
    {
        var vector = UserFeatureVector.Empty(Guid.NewGuid(), DateTime.UtcNow);

        vector.HasRatings.Should().BeFalse();
        vector.CalculateSuitabilityMultiplier([], [], null).Should().Be(1.0);
        vector.CalculateSuitabilityMultiplier([Guid.NewGuid()], [Guid.NewGuid()], "Anyone").Should().Be(1.0);
    }

    [Fact]
    public void CalculateSuitabilityMultiplier_AtTheLowestWeights_ShouldStayPositive()
    {
        var genre = Guid.NewGuid();
        var vector = UserFeatureVector.Empty(Guid.NewGuid(), DateTime.UtcNow) with
        {
            GenreWeights = new Dictionary<Guid, double> { [genre] = ShuffleDomainConstants.MinFeatureWeight }
        };

        vector.HasRatings.Should().BeTrue();
        vector.CalculateSuitabilityMultiplier([], [genre], null).Should().BeGreaterThan(0);
    }
}
