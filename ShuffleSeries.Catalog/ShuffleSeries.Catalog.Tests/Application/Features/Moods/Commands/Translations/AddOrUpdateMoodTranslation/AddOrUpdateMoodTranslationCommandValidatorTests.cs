using FluentValidation.TestHelper;
using ShuffleSeries.Catalog.Application.Features.Moods.Commands.Translations.AddOrUpdateMoodTranslation;

namespace ShuffleSeries.Catalog.Tests.Application.Features.Moods.Commands.Translations.AddOrUpdateMoodTranslation;

public class AddOrUpdateMoodTranslationCommandValidatorTests
{
    private readonly AddOrUpdateMoodTranslationCommandValidator _validator = new();

    [Fact]
    public void Should_NotHaveAnyError_When_CommandIsValid()
    {
        var result = _validator.TestValidate(new AddOrUpdateMoodTranslationCommand(Guid.NewGuid(), "tr", "Neşeli", "Açıklama", "komedi,hafif"));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Should_HaveError_When_MoodIdIsEmpty()
    {
        var result = _validator.TestValidate(new AddOrUpdateMoodTranslationCommand(Guid.Empty, "tr", "Ad", "Açıklama"));
        result.ShouldHaveValidationErrorFor(x => x.MoodId)
            .WithErrorMessage("Mood ID is required.");
    }

    [Fact]
    public void Should_HaveError_When_NameIsEmpty()
    {
        var result = _validator.TestValidate(new AddOrUpdateMoodTranslationCommand(Guid.NewGuid(), "tr", "", "Açıklama"));
        result.ShouldHaveValidationErrorFor(x => x.Name)
            .WithErrorMessage("Mood name is required.");
    }

    [Fact]
    public void Should_HaveError_When_NameIsTooLong()
    {
        var result = _validator.TestValidate(new AddOrUpdateMoodTranslationCommand(Guid.NewGuid(), "tr", new string('a', 101), "Açıklama"));
        result.ShouldHaveValidationErrorFor(x => x.Name)
            .WithErrorMessage("Mood name cannot exceed 100 characters.");
    }

    [Fact]
    public void Should_HaveError_When_DescriptionIsEmpty()
    {
        var result = _validator.TestValidate(new AddOrUpdateMoodTranslationCommand(Guid.NewGuid(), "tr", "Ad", ""));
        result.ShouldHaveValidationErrorFor(x => x.Description)
            .WithErrorMessage("Mood description is required.");
    }

    [Fact]
    public void Should_HaveError_When_DescriptionIsTooLong()
    {
        var result = _validator.TestValidate(new AddOrUpdateMoodTranslationCommand(Guid.NewGuid(), "tr", "Ad", new string('a', 501)));
        result.ShouldHaveValidationErrorFor(x => x.Description)
            .WithErrorMessage("Mood description cannot exceed 500 characters.");
    }

    [Fact]
    public void Should_HaveError_When_VibeTagsIsTooLong()
    {
        var result = _validator.TestValidate(new AddOrUpdateMoodTranslationCommand(Guid.NewGuid(), "tr", "Ad", "Açıklama", new string('a', 501)));
        result.ShouldHaveValidationErrorFor(x => x.VibeTags)
            .WithErrorMessage("Vibe tags cannot exceed 500 characters.");
    }

    [Fact]
    public void Should_HaveError_When_LanguageCodeIsInvalid()
    {
        var result = _validator.TestValidate(new AddOrUpdateMoodTranslationCommand(Guid.NewGuid(), "zz", "Ad", "Açıklama"));
        result.ShouldHaveValidationErrorFor(x => x.LanguageCode);
    }
}
