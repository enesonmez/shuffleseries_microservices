using FluentValidation.TestHelper;
using ShuffleSeries.Catalog.Application.Features.MediaAssociations.Commands.Platforms.AddMediaPlatform;

namespace ShuffleSeries.Catalog.Tests.Application.Features.MediaAssociations.Commands.Platforms.AddMediaPlatform;

public class AddMediaPlatformCommandValidatorTests
{
    private readonly AddMediaPlatformCommandValidator _validator = new();

    [Fact]
    public void Should_NotHaveAnyError_When_CommandIsValid()
    {
        var result = _validator.TestValidate(new AddMediaPlatformCommand(Guid.NewGuid(), Guid.NewGuid(), "TR", "https://www.netflix.com/title/1", "nflx://title/1"));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Should_HaveError_When_MediaIdIsEmpty()
    {
        var result = _validator.TestValidate(new AddMediaPlatformCommand(Guid.Empty, Guid.NewGuid(), "TR", "https://example.com"));
        result.ShouldHaveValidationErrorFor(x => x.MediaId)
            .WithErrorMessage("Media ID is required.");
    }

    [Fact]
    public void Should_HaveError_When_PlatformIdIsEmpty()
    {
        var result = _validator.TestValidate(new AddMediaPlatformCommand(Guid.NewGuid(), Guid.Empty, "TR", "https://example.com"));
        result.ShouldHaveValidationErrorFor(x => x.PlatformId)
            .WithErrorMessage("Platform ID is required.");
    }

    [Fact]
    public void Should_HaveError_When_WebUrlIsEmpty()
    {
        var result = _validator.TestValidate(new AddMediaPlatformCommand(Guid.NewGuid(), Guid.NewGuid(), "TR", ""));
        result.ShouldHaveValidationErrorFor(x => x.WebUrl)
            .WithErrorMessage("Web URL is required.");
    }

    [Fact]
    public void Should_HaveError_When_WebUrlIsInvalid()
    {
        var result = _validator.TestValidate(new AddMediaPlatformCommand(Guid.NewGuid(), Guid.NewGuid(), "TR", "javascript:alert(1)"));
        result.ShouldHaveValidationErrorFor(x => x.WebUrl);
    }

    [Fact]
    public void Should_HaveError_When_WebUrlIsTooLong()
    {
        var result = _validator.TestValidate(new AddMediaPlatformCommand(Guid.NewGuid(), Guid.NewGuid(), "TR", "https://example.com/" + new string('a', 500)));
        result.ShouldHaveValidationErrorFor(x => x.WebUrl)
            .WithErrorMessage("Web URL cannot exceed 500 characters.");
    }

    [Fact]
    public void Should_HaveError_When_AppSchemeUrlIsTooLong()
    {
        var result = _validator.TestValidate(new AddMediaPlatformCommand(Guid.NewGuid(), Guid.NewGuid(), "TR", "https://example.com", "nflx://" + new string('a', 200)));
        result.ShouldHaveValidationErrorFor(x => x.AppSchemeUrl)
            .WithErrorMessage("App scheme URL cannot exceed 200 characters.");
    }
}
