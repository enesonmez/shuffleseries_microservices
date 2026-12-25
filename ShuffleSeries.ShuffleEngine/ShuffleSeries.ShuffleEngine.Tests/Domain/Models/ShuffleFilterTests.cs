using ShuffleSeries.ShuffleEngine.Tests.Common;

namespace ShuffleSeries.ShuffleEngine.Tests.Domain.Models;

public class ShuffleFilterTests
{
    private readonly Guid _netflix = Guid.NewGuid();
    private readonly Guid _mood = Guid.NewGuid();
    private readonly Guid _series = Guid.NewGuid();

    [Fact]
    public void Matches_WithoutAnyRule_ShouldAcceptEveryTitle() =>
        TestCandidates.AnyTitle.Matches(TestCandidates.Create()).Should().BeTrue();

    [Fact]
    public void Matches_ShouldApplyEachHardFilter()
    {
        var title = TestCandidates.Create(rating: 8.0, year: 2010, platformIds: [_netflix], moodIds: [_mood], seriesId: _series);
        var any = TestCandidates.AnyTitle;

        (any with { PlatformIds = [Guid.NewGuid(), _netflix] }).Matches(title).Should().BeTrue();
        (any with { PlatformIds = [Guid.NewGuid()] }).Matches(title).Should().BeFalse();
        (any with { MoodId = _mood }).Matches(title).Should().BeTrue();
        (any with { MoodId = Guid.NewGuid() }).Matches(title).Should().BeFalse();
        (any with { Year = 2010 }).Matches(title).Should().BeTrue();
        (any with { Year = 2011 }).Matches(title).Should().BeFalse();
        (any with { MinRating = 8.0 }).Matches(title).Should().BeTrue();
        (any with { MinRating = 8.1 }).Matches(title).Should().BeFalse();
        (any with { SeriesId = _series }).Matches(title).Should().BeTrue();
        (any with { SeriesId = Guid.NewGuid() }).Matches(title).Should().BeFalse();
        (any with { ExcludedIds = new HashSet<Guid> { title.Id } }).Matches(title).Should().BeFalse();
    }

    [Fact]
    public void Matches_ShouldRejectTitlesThatCannotBeWatchedInTheCountry()
    {
        var onlyInTurkey = TestCandidates.Create(platformIds: [_netflix]);
        var inUsa = TestCandidates.AnyTitle with { CountryCode = "US" };

        inUsa.Matches(onlyInTurkey).Should().BeFalse("no platform filter still means 'watchable here'");
        (inUsa with { PlatformIds = [_netflix] }).Matches(onlyInTurkey).Should().BeFalse("the platform has it, but not in this country");
        inUsa.Matches(TestCandidates.Create(platformIds: [_netflix], country: "US")).Should().BeTrue();
    }

    [Fact]
    public void Matches_ShouldNotMixThePlatformOfOneCountryWithAnother()
    {
        var prime = Guid.NewGuid();
        var title = TestCandidates.Create() with { Availability = [new("TR", _netflix), new("US", prime)] };

        (TestCandidates.AnyTitle with { PlatformIds = [prime] }).Matches(title).Should().BeFalse();
        (TestCandidates.AnyTitle with { PlatformIds = [_netflix] }).Matches(title).Should().BeTrue();
    }

    [Fact]
    public void Matches_WithSafetyNetOnly_ShouldRejectHighRatingsFromAHandfulOfVotes()
    {
        var safetyNet = TestCandidates.AnyTitle with { SafetyNetOnly = true };

        safetyNet.Matches(TestCandidates.Create(rating: 8.0, votes: 300_000)).Should().BeTrue();
        safetyNet.Matches(TestCandidates.Create(rating: 9.8, votes: 12)).Should().BeFalse();
    }
}
