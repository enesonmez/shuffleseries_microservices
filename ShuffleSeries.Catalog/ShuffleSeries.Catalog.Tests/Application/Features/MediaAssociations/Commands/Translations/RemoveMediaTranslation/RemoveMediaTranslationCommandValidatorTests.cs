using FluentValidation.TestHelper;
using ShuffleSeries.Catalog.Application.Features.MediaAssociations.Commands.Translations.RemoveMediaTranslation;

namespace ShuffleSeries.Catalog.Tests.Application.Features.MediaAssociations.Commands.Translations.RemoveMediaTranslation;

public class RemoveMediaTranslationCommandValidatorTests
{
    private readonly RemoveMediaTranslationCommandValidator _validator = new();

    [Fact]
    public void Should_NotHaveAnyError_When_CommandIsValid()
    {
        var result = _validator.TestValidate(new RemoveMediaTranslationCommand(Guid.NewGuid(), "en"));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Should_HaveError_When_MediaIdIsEmpty()
    {
        var result = _validator.TestValidate(new RemoveMediaTranslationCommand(Guid.Empty, "en"));
        result.ShouldHaveValidationErrorFor(x => x.MediaId)
            .WithErrorMessage("Media ID is required.");
    }

    [Fact]
    public void Should_HaveError_When_LanguageCodeIsEmpty()
    {
        var result = _validator.TestValidate(new RemoveMediaTranslationCommand(Guid.NewGuid(), ""));
        result.ShouldHaveValidationErrorFor(x => x.LanguageCode)
            .WithErrorMessage("Language code is required.");
    }

    [Fact]
    public void Should_HaveError_When_LanguageCodeIsInvalid()
    {
        var result = _validator.TestValidate(new RemoveMediaTranslationCommand(Guid.NewGuid(), "zz"));
        result.ShouldHaveValidationErrorFor(x => x.LanguageCode);
    }
}
