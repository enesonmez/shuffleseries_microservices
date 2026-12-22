using FluentValidation.TestHelper;
using ShuffleSeries.Catalog.Application.Features.MediaAssociations.Commands.Moods.RemoveMediaMood;

namespace ShuffleSeries.Catalog.Tests.Application.Features.MediaAssociations.Commands.Moods.RemoveMediaMood;

public class RemoveMediaMoodCommandValidatorTests
{
    private readonly RemoveMediaMoodCommandValidator _validator = new();

    [Fact]
    public void Should_NotHaveAnyError_When_CommandIsValid()
    {
        var result = _validator.TestValidate(new RemoveMediaMoodCommand(Guid.NewGuid(), Guid.NewGuid()));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Should_HaveError_When_MediaIdIsEmpty()
    {
        var result = _validator.TestValidate(new RemoveMediaMoodCommand(Guid.Empty, Guid.NewGuid()));
        result.ShouldHaveValidationErrorFor(x => x.MediaId)
            .WithErrorMessage("Media ID is required.");
    }

    [Fact]
    public void Should_HaveError_When_MoodIdIsEmpty()
    {
        var result = _validator.TestValidate(new RemoveMediaMoodCommand(Guid.NewGuid(), Guid.Empty));
        result.ShouldHaveValidationErrorFor(x => x.MoodId)
            .WithErrorMessage("Mood ID is required.");
    }
}
