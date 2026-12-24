using ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Queries.GetSimilarCards;

namespace ShuffleSeries.ShuffleEngine.Tests.Application.Features.Recommendations.Queries.GetSimilarCards;

public class GetSimilarCardsQueryValidatorTests
{
    [Theory]
    [InlineData(1, 0, true)]
    [InlineData(5, 20, true)]
    [InlineData(6, 0, false)]
    [InlineData(1, 21, false)]
    public void Validate_ShouldEnforceLimits(int count, int idCount, bool isValid)
    {
        Guid[] ids = [.. Enumerable.Range(0, idCount).Select(_ => Guid.NewGuid())];

        new GetSimilarCardsQueryValidator()
            .Validate(new GetSimilarCardsQuery(Guid.NewGuid(), Guid.NewGuid(), "tr", count, ids, ids))
            .IsValid.Should().Be(isValid);
    }
}
