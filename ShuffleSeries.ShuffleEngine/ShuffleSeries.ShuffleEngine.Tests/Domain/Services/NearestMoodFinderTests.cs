using ShuffleSeries.ShuffleEngine.Domain.Models;
using ShuffleSeries.ShuffleEngine.Domain.Services;
using ShuffleSeries.ShuffleEngine.Tests.Common;

namespace ShuffleSeries.ShuffleEngine.Tests.Domain.Services;

public class NearestMoodFinderTests
{
    private readonly Guid _requested = Guid.NewGuid();
    private readonly Guid _close = Guid.NewGuid();
    private readonly Guid _far = Guid.NewGuid();

    [Fact]
    public void Find_ShouldPreferTheMoodThatAppearsTogetherWithTheRequestedOne()
    {
        var seen = TestCandidates.Create(moodIds: [_requested, _close]);
        ShuffleCandidate[] catalog =
        [
            seen,
            TestCandidates.Create(moodIds: [_close]),
            TestCandidates.Create(moodIds: [_far]),
            TestCandidates.Create(moodIds: [_far]),
            TestCandidates.Create(moodIds: [_far])
        ];
        var filter = TestCandidates.AnyTitle with { MoodId = _requested, ExcludedIds = new HashSet<Guid> { seen.Id } };

        NearestMoodFinder.Find(catalog, _requested, filter).Should().Be(new MoodSuggestion(_close, 1));
    }

    [Fact]
    public void Find_ShouldSkipMoodsWithoutCardsOnTheUsersPlatforms()
    {
        var platform = Guid.NewGuid();
        ShuffleCandidate[] catalog =
        [
            TestCandidates.Create(moodIds: [_requested, _close]),
            TestCandidates.Create(moodIds: [_far], platformIds: [platform])
        ];
        var filter = TestCandidates.AnyTitle with { MoodId = _requested, PlatformIds = [platform] };

        NearestMoodFinder.Find(catalog, _requested, filter).Should().Be(new MoodSuggestion(_far, 1));
    }

    [Fact]
    public void Find_WhenNoOtherMoodHasCards_ShouldReturnNull() =>
        NearestMoodFinder.Find([TestCandidates.Create(moodIds: [_requested])], _requested, TestCandidates.AnyTitle)
            .Should().BeNull();
}
