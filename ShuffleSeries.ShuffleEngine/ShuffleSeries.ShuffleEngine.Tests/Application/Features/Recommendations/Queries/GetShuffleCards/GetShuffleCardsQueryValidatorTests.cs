using ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Queries.GetShuffleCards;
using ShuffleSeries.ShuffleEngine.Domain.Enums;

namespace ShuffleSeries.ShuffleEngine.Tests.Application.Features.Recommendations.Queries.GetShuffleCards;

public class GetShuffleCardsQueryValidatorTests
{
    private static readonly GetShuffleCardsQuery _valid =
        new(ShuffleMode.Movies, Guid.NewGuid(), HasPremiumClaim: false, "tr", "TR", Count: 1, [], []);

    private readonly GetShuffleCardsQueryValidator _validator = new();

    public static TheoryData<GetShuffleCardsQuery, bool> Queries => new()
    {
        { _valid, true },
        { _valid with { Count = 5, MoodId = Guid.NewGuid(), MinRating = 8, Year = 2010 }, true },
        { _valid with { PlatformIds = Ids(20), ExcludeIds = Ids(20) }, true },
        { _valid with { Country = "us" }, true },
        { _valid with { Country = "" }, false },
        { _valid with { Country = "USA" }, false },
        { _valid with { Count = 0 }, false },
        { _valid with { Count = 6 }, false },
        { _valid with { PlatformIds = Ids(21) }, false },
        { _valid with { ExcludeIds = Ids(21) }, false },
        { _valid with { MoodId = Guid.Empty }, false },
        { _valid with { MinRating = -0.1 }, false },
        { _valid with { MinRating = 10.1 }, false },
        { _valid with { MinRating = double.NaN }, false },
        { _valid with { Year = 1700 }, false }
    };

    [Theory]
    [MemberData(nameof(Queries), DisableDiscoveryEnumeration = true)]
    public void Validate_ShouldEnforceLimits(GetShuffleCardsQuery query, bool isValid) =>
        _validator.Validate(query).IsValid.Should().Be(isValid);

    private static Guid[] Ids(int count) => [.. Enumerable.Range(0, count).Select(_ => Guid.NewGuid())];
}
