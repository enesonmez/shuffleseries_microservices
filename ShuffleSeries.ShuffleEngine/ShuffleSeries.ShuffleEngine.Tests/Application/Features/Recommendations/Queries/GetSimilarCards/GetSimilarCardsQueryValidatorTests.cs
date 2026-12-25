using ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Queries.GetSimilarCards;

namespace ShuffleSeries.ShuffleEngine.Tests.Application.Features.Recommendations.Queries.GetSimilarCards;

public class GetSimilarCardsQueryValidatorTests
{
    [Theory]
    [InlineData("TR", 1, 0, true)]
    [InlineData("TR", 5, 20, true)]
    [InlineData("TR", 6, 0, false)]
    [InlineData("TR", 1, 21, false)]
    [InlineData("", 1, 0, false)]
    public void Validate_ShouldEnforceLimits(string country, int count, int idCount, bool isValid)
    {
        Guid[] ids = [.. Enumerable.Range(0, idCount).Select(_ => Guid.NewGuid())];

        new GetSimilarCardsQueryValidator()
            .Validate(new GetSimilarCardsQuery(Guid.NewGuid(), Guid.NewGuid(), "tr", country, count, ids, ids))
            .IsValid.Should().Be(isValid);
    }
}
