using ShuffleSeries.ShuffleEngine.Application.Common.Extensions;
using ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Responses;
using ShuffleSeries.ShuffleEngine.Domain.Enums;
using ShuffleSeries.ShuffleEngine.Tests.Common;

namespace ShuffleSeries.ShuffleEngine.Tests.Application.Common.Extensions;

public class ShuffleCardExtensionsTests
{
    [Theory]
    [InlineData("en", "Inception", "en")]
    [InlineData("tr", "Başlangıç", "tr")]
    [InlineData("de", "Başlangıç", "tr")]
    public void ToCard_ShouldUseTheRequestedLanguageAndFallBackToTurkish(string language, string title, string resolved)
    {
        var card = TestSnapshots.Movie(Guid.NewGuid(), ("en", "Inception"), ("tr", "Başlangıç")).ToCard(language, "TR");

        card.Title.Should().Be(title);
        card.ResolvedLanguage.Should().Be(resolved);
        card.Episode.Should().BeNull();
        card.Platforms.Should().ContainSingle().Which.AppSchemeUrl.Should().Be("netflix://title/1");
    }

    [Fact]
    public void ToCard_ShouldFallBackToAnyLanguage_AndNeverFailWithoutTranslations()
    {
        TestSnapshots.Movie(Guid.NewGuid(), ("fr", "Origine")).ToCard("tr", "TR").ResolvedLanguage.Should().Be("fr");
        TestSnapshots.Movie(Guid.NewGuid()).ToCard("tr", "TR").Title.Should().BeEmpty();
    }

    [Fact]
    public void ToCard_ForAnEpisode_ShouldCarryItsSeriesAndPosition()
    {
        var seriesId = Guid.NewGuid();

        var card = TestSnapshots.Episode(Guid.NewGuid(), seriesId).ToCard("en", "TR");

        card.Kind.Should().Be(ShuffleMediaKind.StandaloneEpisode);
        card.PosterUrl.Should().Be("https://img/series.jpg");
        card.BackdropUrl.Should().Be("https://img/still.jpg");
        card.Episode.Should().Be(new ShuffleEpisodeInfoResponse(seriesId, "Black Mirror", 3, 4));
    }
}
