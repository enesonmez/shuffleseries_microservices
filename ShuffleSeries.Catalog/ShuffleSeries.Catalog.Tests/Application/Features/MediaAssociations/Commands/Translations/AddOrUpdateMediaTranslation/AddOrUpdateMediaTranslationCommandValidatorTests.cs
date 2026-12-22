using FluentValidation.TestHelper;
using ShuffleSeries.Catalog.Application.Features.MediaAssociations.Commands.Translations.AddOrUpdateMediaTranslation;

namespace ShuffleSeries.Catalog.Tests.Application.Features.MediaAssociations.Commands.Translations.AddOrUpdateMediaTranslation;

public class AddOrUpdateMediaTranslationCommandValidatorTests
{
    private readonly AddOrUpdateMediaTranslationCommandValidator _validator = new();

    [Fact]
    public void Should_NotHaveAnyError_When_CommandIsValid()
    {
        var result = _validator.TestValidate(new AddOrUpdateMediaTranslationCommand(Guid.NewGuid(), "en", "Inception", "A thief who steals secrets.", "Your mind is the scene of the crime."));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Should_HaveError_When_MediaIdIsEmpty()
    {
        var result = _validator.TestValidate(new AddOrUpdateMediaTranslationCommand(Guid.Empty, "en", "Title", "Overview"));
        result.ShouldHaveValidationErrorFor(x => x.MediaId)
            .WithErrorMessage("Media ID is required.");
    }

    [Fact]
    public void Should_HaveError_When_TitleIsEmpty()
    {
        var result = _validator.TestValidate(new AddOrUpdateMediaTranslationCommand(Guid.NewGuid(), "en", "", "Overview"));
        result.ShouldHaveValidationErrorFor(x => x.Title)
            .WithErrorMessage("Title is required.");
    }

    [Fact]
    public void Should_HaveError_When_TitleIsTooLong()
    {
        var result = _validator.TestValidate(new AddOrUpdateMediaTranslationCommand(Guid.NewGuid(), "en", new string('a', 251), "Overview"));
        result.ShouldHaveValidationErrorFor(x => x.Title)
            .WithErrorMessage("Title cannot exceed 250 characters.");
    }

    [Fact]
    public void Should_HaveError_When_OverviewIsEmpty()
    {
        var result = _validator.TestValidate(new AddOrUpdateMediaTranslationCommand(Guid.NewGuid(), "en", "Title", ""));
        result.ShouldHaveValidationErrorFor(x => x.Overview)
            .WithErrorMessage("Overview is required.");
    }

    [Fact]
    public void Should_HaveError_When_OverviewIsTooLong()
    {
        var result = _validator.TestValidate(new AddOrUpdateMediaTranslationCommand(Guid.NewGuid(), "en", "Title", new string('a', 2001)));
        result.ShouldHaveValidationErrorFor(x => x.Overview)
            .WithErrorMessage("Overview cannot exceed 2000 characters.");
    }

    [Fact]
    public void Should_HaveError_When_TaglineIsTooLong()
    {
        var result = _validator.TestValidate(new AddOrUpdateMediaTranslationCommand(Guid.NewGuid(), "en", "Title", "Overview", new string('a', 501)));
        result.ShouldHaveValidationErrorFor(x => x.Tagline)
            .WithErrorMessage("Tagline cannot exceed 500 characters.");
    }

    [Fact]
    public void Should_HaveError_When_LanguageCodeIsInvalid()
    {
        var result = _validator.TestValidate(new AddOrUpdateMediaTranslationCommand(Guid.NewGuid(), "zz", "Title", "Overview"));
        result.ShouldHaveValidationErrorFor(x => x.LanguageCode);
    }
}
