using FluentValidation.TestHelper;
using ShuffleSeries.Catalog.Application.Features.MediaAssociations.Commands.Moods.AddMediaMood;

namespace ShuffleSeries.Catalog.Tests.Application.Features.MediaAssociations.Commands.Moods.AddMediaMood;

public class AddMediaMoodCommandValidatorTests
{
    private readonly AddMediaMoodCommandValidator _validator = new();

    [Fact]
    public void Should_NotHaveAnyError_When_CommandIsValid()
    {
        var result = _validator.TestValidate(new AddMediaMoodCommand(Guid.NewGuid(), Guid.NewGuid()));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Should_HaveError_When_MediaIdIsEmpty()
    {
        var result = _validator.TestValidate(new AddMediaMoodCommand(Guid.Empty, Guid.NewGuid()));
        result.ShouldHaveValidationErrorFor(x => x.MediaId)
            .WithErrorMessage("Media ID is required.");
    }

    [Fact]
    public void Should_HaveError_When_MoodIdIsEmpty()
    {
        var result = _validator.TestValidate(new AddMediaMoodCommand(Guid.NewGuid(), Guid.Empty));
        result.ShouldHaveValidationErrorFor(x => x.MoodId)
            .WithErrorMessage("Mood ID is required.");
    }
}
