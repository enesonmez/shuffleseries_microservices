using FluentValidation.TestHelper;
using ShuffleSeries.Catalog.Application.Features.MediaAssociations.Commands.Platforms.RemoveMediaPlatform;

namespace ShuffleSeries.Catalog.Tests.Application.Features.MediaAssociations.Commands.Platforms.RemoveMediaPlatform;

public class RemoveMediaPlatformCommandValidatorTests
{
    private readonly RemoveMediaPlatformCommandValidator _validator = new();

    [Fact]
    public void Should_NotHaveAnyError_When_CommandIsValid()
    {
        var result = _validator.TestValidate(new RemoveMediaPlatformCommand(Guid.NewGuid(), Guid.NewGuid(), "TR"));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Should_HaveError_When_MediaIdIsEmpty()
    {
        var result = _validator.TestValidate(new RemoveMediaPlatformCommand(Guid.Empty, Guid.NewGuid(), "TR"));
        result.ShouldHaveValidationErrorFor(x => x.MediaId)
            .WithErrorMessage("Media ID is required.");
    }

    [Fact]
    public void Should_HaveError_When_PlatformIdIsEmpty()
    {
        var result = _validator.TestValidate(new RemoveMediaPlatformCommand(Guid.NewGuid(), Guid.Empty, "TR"));
        result.ShouldHaveValidationErrorFor(x => x.PlatformId)
            .WithErrorMessage("Platform ID is required.");
    }
}
