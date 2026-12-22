using FluentValidation.TestHelper;
using ShuffleSeries.Catalog.Application.Features.Moods.Commands.Translations.RemoveMoodTranslation;

namespace ShuffleSeries.Catalog.Tests.Application.Features.Moods.Commands.Translations.RemoveMoodTranslation;

public class RemoveMoodTranslationCommandValidatorTests
{
    private readonly RemoveMoodTranslationCommandValidator _validator = new();

    [Fact]
    public void Should_NotHaveAnyError_When_CommandIsValid()
    {
        var result = _validator.TestValidate(new RemoveMoodTranslationCommand(Guid.NewGuid(), "tr"));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Should_HaveError_When_MoodIdIsEmpty()
    {
        var result = _validator.TestValidate(new RemoveMoodTranslationCommand(Guid.Empty, "tr"));
        result.ShouldHaveValidationErrorFor(x => x.MoodId)
            .WithErrorMessage("Mood ID is required.");
    }

    [Fact]
    public void Should_HaveError_When_LanguageCodeIsEmpty()
    {
        var result = _validator.TestValidate(new RemoveMoodTranslationCommand(Guid.NewGuid(), ""));
        result.ShouldHaveValidationErrorFor(x => x.LanguageCode)
            .WithErrorMessage("Language code is required.");
    }

    [Fact]
    public void Should_HaveError_When_LanguageCodeIsInvalid()
    {
        var result = _validator.TestValidate(new RemoveMoodTranslationCommand(Guid.NewGuid(), "zz"));
        result.ShouldHaveValidationErrorFor(x => x.LanguageCode);
    }
}
