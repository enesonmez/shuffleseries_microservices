using FluentValidation.TestHelper;
using ShuffleSeries.Catalog.Application.Features.Moods.Commands.DeleteMood;

namespace ShuffleSeries.Catalog.Tests.Application.Features.Moods.Commands.DeleteMood;

public class DeleteMoodCommandValidatorTests
{
    private readonly DeleteMoodCommandValidator _validator = new();

    [Fact]
    public void Should_NotHaveAnyError_When_CommandIsValid()
    {
        var result = _validator.TestValidate(new DeleteMoodCommand(Guid.NewGuid()));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Should_HaveError_When_IdIsEmpty()
    {
        var result = _validator.TestValidate(new DeleteMoodCommand(Guid.Empty));
        result.ShouldHaveValidationErrorFor(x => x.Id)
            .WithErrorMessage("Mood ID is required.");
    }
}
