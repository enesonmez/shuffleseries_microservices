using FluentValidation;
using ShuffleSeries.Catalog.Application.Common.Validators;

namespace ShuffleSeries.Catalog.Tests.Application.Common.Validators;

public class CatalogRuleBuilderExtensionsTests
{
    [Theory]
    [InlineData("tt0111161", true)]
    [InlineData("tt1234567890", true)]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("tt123456", false)]
    [InlineData("tt12345678901", false)]
    [InlineData("nm0111161", false)]
    public void MustBeImdbId_ShouldAcceptOnlyTheImdbFormat(string? value, bool isValid) =>
        Check(rule => rule.MustBeImdbId(), value).Should().Be(isValid);

    [Theory]
    [InlineData("/assets/moods/beyin-yakanlar-v1.webp", true)]
    [InlineData("https://cdn.example.com/x.webp", true)]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("//evil.example/x.webp", false)]
    [InlineData("/other/x.webp", false)]
    [InlineData("javascript:alert(1)", false)]
    public void MustBeHttpUrlOrAssetPath_ShouldAcceptOnlyOurFilesAndHttp(string? value, bool isValid) =>
        Check(rule => rule.MustBeHttpUrlOrAssetPath(), value).Should().Be(isValid);

    private static bool Check(Action<IRuleBuilder<string[], string?>> rule, string? value)
    {
        var validator = new InlineValidator<string[]>();
        rule(validator.RuleFor(x => x[0]));
        return validator.Validate([value!]).IsValid;
    }
}
