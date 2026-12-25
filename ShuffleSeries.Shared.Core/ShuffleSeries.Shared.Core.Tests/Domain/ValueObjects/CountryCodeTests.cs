using ShuffleSeries.Shared.Core.Domain.ValueObjects;

namespace ShuffleSeries.Shared.Core.Tests.Domain.ValueObjects;

public class CountryCodeTests
{
    [Theory]
    [InlineData("TR", "TR")]
    [InlineData("us", "US")]
    [InlineData("id", "ID")] // stays "ID" under the Turkish culture too
    public void Normalize_ShouldReturnUpperCase(string code, string expected) =>
        CountryCode.Normalize(code).Should().Be(expected);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("T")]
    [InlineData("TUR")]
    [InlineData("T1")]
    [InlineData("TÜ")]
    public void Normalize_ShouldRejectAnythingElse(string? code)
    {
        CountryCode.IsValid(code).Should().BeFalse();
        FluentActions.Invoking(() => CountryCode.Normalize(code)).Should().Throw<ArgumentException>();
    }
}
