using FluentValidation.TestHelper;
using ShuffleSeries.Catalog.Application.Features.Genres.Commands.Translations.AddOrUpdateGenreTranslation;

namespace ShuffleSeries.Catalog.Tests.Application.Features.Genres.Commands.Translations.AddOrUpdateGenreTranslation;

public class AddOrUpdateGenreTranslationCommandValidatorTests
{
    private readonly AddOrUpdateGenreTranslationCommandValidator _validator = new();

    [Fact]
    public void Should_NotHaveAnyError_When_CommandIsValid()
    {
        var result = _validator.TestValidate(new AddOrUpdateGenreTranslationCommand(Guid.NewGuid(), "tr", "Bilim Kurgu", "Açıklama"));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Should_HaveError_When_GenreIdIsEmpty()
    {
        var result = _validator.TestValidate(new AddOrUpdateGenreTranslationCommand(Guid.Empty, "tr", "Bilim Kurgu"));
        result.ShouldHaveValidationErrorFor(x => x.GenreId)
            .WithErrorMessage("Genre ID is required.");
    }

    [Fact]
    public void Should_HaveError_When_NameIsEmpty()
    {
        var result = _validator.TestValidate(new AddOrUpdateGenreTranslationCommand(Guid.NewGuid(), "tr", ""));
        result.ShouldHaveValidationErrorFor(x => x.Name)
            .WithErrorMessage("Genre name is required.");
    }

    [Fact]
    public void Should_HaveError_When_NameIsTooLong()
    {
        var result = _validator.TestValidate(new AddOrUpdateGenreTranslationCommand(Guid.NewGuid(), "tr", new string('a', 101)));
        result.ShouldHaveValidationErrorFor(x => x.Name)
            .WithErrorMessage("Genre name cannot exceed 100 characters.");
    }

    [Fact]
    public void Should_HaveError_When_DescriptionIsTooLong()
    {
        var result = _validator.TestValidate(new AddOrUpdateGenreTranslationCommand(Guid.NewGuid(), "tr", "Ad", new string('a', 501)));
        result.ShouldHaveValidationErrorFor(x => x.Description)
            .WithErrorMessage("Genre description cannot exceed 500 characters.");
    }

    [Fact]
    public void Should_HaveError_When_LanguageCodeIsInvalid()
    {
        var result = _validator.TestValidate(new AddOrUpdateGenreTranslationCommand(Guid.NewGuid(), "zz", "Ad"));
        result.ShouldHaveValidationErrorFor(x => x.LanguageCode);
    }
}
