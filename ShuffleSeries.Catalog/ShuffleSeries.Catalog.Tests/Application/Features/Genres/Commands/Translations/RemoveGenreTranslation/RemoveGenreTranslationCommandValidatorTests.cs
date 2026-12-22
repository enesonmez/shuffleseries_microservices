using FluentValidation.TestHelper;
using ShuffleSeries.Catalog.Application.Features.Genres.Commands.Translations.RemoveGenreTranslation;

namespace ShuffleSeries.Catalog.Tests.Application.Features.Genres.Commands.Translations.RemoveGenreTranslation;

public class RemoveGenreTranslationCommandValidatorTests
{
    private readonly RemoveGenreTranslationCommandValidator _validator = new();

    [Fact]
    public void Should_NotHaveAnyError_When_CommandIsValid()
    {
        var result = _validator.TestValidate(new RemoveGenreTranslationCommand(Guid.NewGuid(), "tr"));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Should_HaveError_When_GenreIdIsEmpty()
    {
        var result = _validator.TestValidate(new RemoveGenreTranslationCommand(Guid.Empty, "tr"));
        result.ShouldHaveValidationErrorFor(x => x.GenreId)
            .WithErrorMessage("Genre ID is required.");
    }

    [Fact]
    public void Should_HaveError_When_LanguageCodeIsEmpty()
    {
        var result = _validator.TestValidate(new RemoveGenreTranslationCommand(Guid.NewGuid(), ""));
        result.ShouldHaveValidationErrorFor(x => x.LanguageCode)
            .WithErrorMessage("Language code is required.");
    }

    [Fact]
    public void Should_HaveError_When_LanguageCodeIsInvalid()
    {
        var result = _validator.TestValidate(new RemoveGenreTranslationCommand(Guid.NewGuid(), "zz"));
        result.ShouldHaveValidationErrorFor(x => x.LanguageCode);
    }
}
