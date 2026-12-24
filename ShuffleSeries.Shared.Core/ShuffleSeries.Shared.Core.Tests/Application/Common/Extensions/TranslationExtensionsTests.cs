using ShuffleSeries.Shared.Core.Application.Common.Extensions;

namespace ShuffleSeries.Shared.Core.Tests.Application.Common.Extensions;

public class TranslationExtensionsTests
{
    [Theory]
    [InlineData("de", "de,en,tr", "de")]
    [InlineData("fr", "de,en,tr", "tr")]
    [InlineData("fr", "de,en", "en")]
    [InlineData("fr", "de", "de")]
    public void Localize_ShouldPickRequestedThenTurkishThenEnglishThenFirst(string requested, string available, string expected)
    {
        var translations = available.Split(',').ToDictionary(language => language, language => $"title-{language}");

        var (text, language) = translations.Localize(requested, string.Empty);

        language.Should().Be(expected);
        text.Should().Be($"title-{expected}");
    }

    [Fact]
    public void Localize_WhenThereIsNoText_ShouldReturnFallbackInRequestedLanguage()
    {
        var (text, language) = new Dictionary<string, string>().Localize("en", "-");

        (text, language).Should().Be(("-", "en"));
    }
}
