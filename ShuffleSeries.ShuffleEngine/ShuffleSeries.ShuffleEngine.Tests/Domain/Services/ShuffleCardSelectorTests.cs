using ShuffleSeries.ShuffleEngine.Domain.Constants;
using ShuffleSeries.ShuffleEngine.Domain.Models;
using ShuffleSeries.ShuffleEngine.Domain.Services;
using ShuffleSeries.ShuffleEngine.Tests.Common;

namespace ShuffleSeries.ShuffleEngine.Tests.Domain.Services;

public class ShuffleCardSelectorTests
{
    private const int DrawCount = 5_000;

    [Fact]
    public void Draw_OverRealisticCatalog_ShouldFavourGoodTitlesAndKeepHiddenGemsAlive()
    {
        var random = new Random(42);
        var catalog = CreateCatalog(random, size: 1_000);

        var cards = DrawMany(catalog, random);

        Share(cards, c => c.IsHiddenGem).Should().BeApproximately(ShuffleDomainConstants.HiddenGemShare, 0.03);
        Share(cards, c => c.ImdbRating >= 7.5).Should().BeGreaterThan(0.45);
        Share(cards, c => c.ImdbRating < 6.0).Should().BeLessThan(0.10);
        Share(catalog, c => c.ImdbRating < 6.0).Should().BeGreaterThan(0.25, "the catalog itself must contain plenty of weak titles");
        cards.Distinct().Count().Should().BeGreaterThan(100, "the wheel must stay surprising");
    }

    [Fact]
    public void Draw_ShouldNeverRepeatACard_AndShouldReturnEveryMatchWhenThePoolIsSmall()
    {
        ShuffleCandidate[] catalog = [TestCandidates.Create(8.8), TestCandidates.Create(5.0), TestCandidates.Create(7.4, votes: 9_000)];

        var cards = ShuffleCardSelector.Draw(catalog, TestCandidates.AnyTitle, TestCandidates.NoTastes, 5, new Random(1));

        cards.Should().BeEquivalentTo(catalog);
    }

    [Fact]
    public void Draw_WhenNothingMatches_ShouldReturnNoCards()
    {
        var filter = TestCandidates.AnyTitle with { Year = 1950 };

        ShuffleCardSelector.Draw([TestCandidates.Create()], filter, TestCandidates.NoTastes, 3, new Random(1))
            .Should().BeEmpty();
    }

    [Fact]
    public void Draw_ShouldNotLetTheSeriesWithTheMostEpisodesTakeOverTheWheel()
    {
        var sitcomId = Guid.NewGuid();
        var anthologyId = Guid.NewGuid();
        ShuffleCandidate[] episodes =
        [
            .. Enumerable.Range(0, 236).Select(_ => CreateEpisode(sitcomId, 236)),
            .. Enumerable.Range(0, 6).Select(_ => CreateEpisode(anthologyId, 6))
        ];

        var cards = DrawMany(episodes, new Random(7));

        Share(cards, c => c.SeriesId == sitcomId).Should().BeApproximately(0.5, 0.03);
    }

    [Fact]
    public void Draw_ForEpisodeRoulette_ShouldHalveTheChanceOfLongEpisodesWithoutBanningThem()
    {
        var seriesId = Guid.NewGuid();
        var shortEpisode = CreateEpisode(seriesId, 2, runtimeMinutes: 44);
        var longEpisode = CreateEpisode(seriesId, 2, runtimeMinutes: 63);

        var cards = DrawMany([shortEpisode, longEpisode], new Random(3), preferShortEpisodes: true);

        Share(cards, c => c == longEpisode).Should().BeApproximately(1.0 / 3, 0.02);
    }

    [Fact]
    public void Draw_ShouldChangeTheChanceOfATitleByTheTasteMultiplier()
    {
        var likedGenre = Guid.NewGuid();
        var liked = TestCandidates.Create(genreIds: [likedGenre]);
        var neutral = TestCandidates.Create(genreIds: [Guid.NewGuid()]);
        var tastes = TestCandidates.NoTastes with { GenreWeights = new Dictionary<Guid, double> { [likedGenre] = 0.30 } };

        var cards = DrawMany([liked, neutral], new Random(5), tastes);

        Share(cards, c => c == liked).Should().BeApproximately(1.3 / 2.3, 0.02);
    }

    [Fact]
    public void Draw_WhenLookingForSimilarTitles_ShouldRequireASharedMoodAndSkipTheTitleItself()
    {
        var mood = Guid.NewGuid();
        var genre = Guid.NewGuid();
        var source = TestCandidates.Create(moodIds: [mood], genreIds: [genre]);
        var sameMood = TestCandidates.Create(moodIds: [mood]);
        var sameGenreOnly = TestCandidates.Create(moodIds: [Guid.NewGuid()], genreIds: [genre]);

        var cards = ShuffleCardSelector.Draw(
            [source, sameMood, sameGenreOnly],
            TestCandidates.AnyTitle,
            TestCandidates.NoTastes,
            5,
            new Random(1),
            similarTo: source);

        cards.Should().Equal(sameMood);
    }

    [Fact]
    public void CalculateSimilarity_ShouldBeTheShareOfCommonMoodsGenresAndDirector()
    {
        var mood = Guid.NewGuid();
        var genre = Guid.NewGuid();
        var source = TestCandidates.Create(moodIds: [mood], genreIds: [genre], directorKey: "nolan");

        ShuffleCardSelector.CalculateSimilarity(source, TestCandidates.Create(moodIds: [mood], genreIds: [genre], directorKey: "nolan"))
            .Should().Be(1.0);
        ShuffleCardSelector.CalculateSimilarity(source, TestCandidates.Create(moodIds: [mood], genreIds: [Guid.NewGuid()]))
            .Should().Be(0.25);
    }

    [Fact]
    public void Draw_ShouldNotAllocatePerCandidate()
    {
        var (mood, genre, platform) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var tastes = TestCandidates.NoTastes with
        {
            GenreWeights = new Dictionary<Guid, double> { [genre] = 0.30 },
            DirectorWeights = new Dictionary<string, double> { ["nolan"] = 0.10 }
        };
        var filter = TestCandidates.AnyTitle with { MoodId = mood, PlatformIds = [platform] };
        ShuffleCandidate[] catalog =
        [
            .. Enumerable.Range(0, 10_000).Select(_ => TestCandidates.Create(
                directorKey: "nolan", platformIds: [Guid.NewGuid(), platform], moodIds: [mood], genreIds: [genre]))
        ];
        var random = new Random(1);
        ShuffleCardSelector.Draw(catalog, filter, tastes, 7, random);

        var before = GC.GetAllocatedBytesForCurrentThread();
        ShuffleCardSelector.Draw(catalog, filter, tastes, 7, random);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        allocated.Should().BeLessThan(1_024, "only the returned list may be allocated, whatever the pool size");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(ShuffleCardSelector.MaxDraw + 1)]
    public void Draw_WithCountOutsideTheStackBuffer_ShouldThrow(int count)
    {
        var act = () => ShuffleCardSelector.Draw([], TestCandidates.AnyTitle, TestCandidates.NoTastes, count, new Random(1));

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    private static ShuffleCandidate CreateEpisode(Guid seriesId, int seriesPoolSize, int runtimeMinutes = 30) =>
        TestCandidates.Create(votes: null, runtimeMinutes: runtimeMinutes, seriesId: seriesId, seriesPoolSize: seriesPoolSize, baseScore: 7.5);

    private static List<ShuffleCandidate> DrawMany(
        ShuffleCandidate[] candidates,
        Random random,
        UserFeatureVector? tastes = null,
        bool preferShortEpisodes = false)
    {
        var cards = new List<ShuffleCandidate>(DrawCount);
        for (var i = 0; i < DrawCount; i++)
        {
            cards.AddRange(ShuffleCardSelector.Draw(
                candidates,
                TestCandidates.AnyTitle,
                tastes ?? TestCandidates.NoTastes,
                count: 1,
                random,
                preferShortEpisodes: preferShortEpisodes));
        }

        return cards;
    }

    private static double Share(IReadOnlyCollection<ShuffleCandidate> cards, Func<ShuffleCandidate, bool> predicate) =>
        (double)cards.Count(predicate) / cards.Count;

    // Ratings around 6.4 and log-normal vote counts, close to how real catalogs are spread.
    private static ShuffleCandidate[] CreateCatalog(Random random, int size) =>
        [.. Enumerable.Range(0, size).Select(_ =>
        {
            var rating = Math.Clamp(6.4 + NextGaussian(random), 2.0, 9.5);
            var votes = (int)Math.Pow(10, Math.Clamp(4.1 + ((rating - 6.4) * 0.25) + (NextGaussian(random) * 0.9), 0.7, 6.4));
            var year = 2026 - (int)Math.Min(56, -14 * Math.Log(1 - random.NextDouble()));
            return TestCandidates.Create(rating, votes, year);
        })];

    private static double NextGaussian(Random random) =>
        Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
}
