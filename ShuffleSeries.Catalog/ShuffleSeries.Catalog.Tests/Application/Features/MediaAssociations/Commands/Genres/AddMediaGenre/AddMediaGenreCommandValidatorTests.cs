using FluentValidation.TestHelper;
using ShuffleSeries.Catalog.Application.Features.MediaAssociations.Commands.Genres.AddMediaGenre;

namespace ShuffleSeries.Catalog.Tests.Application.Features.MediaAssociations.Commands.Genres.AddMediaGenre;

public class AddMediaGenreCommandValidatorTests
{
    private readonly AddMediaGenreCommandValidator _validator = new();

    [Fact]
    public void Should_NotHaveAnyError_When_CommandIsValid()
    {
        var result = _validator.TestValidate(new AddMediaGenreCommand(Guid.NewGuid(), Guid.NewGuid()));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Should_HaveError_When_MediaIdIsEmpty()
    {
        var result = _validator.TestValidate(new AddMediaGenreCommand(Guid.Empty, Guid.NewGuid()));
        result.ShouldHaveValidationErrorFor(x => x.MediaId)
            .WithErrorMessage("Media ID is required.");
    }

    [Fact]
    public void Should_HaveError_When_GenreIdIsEmpty()
    {
        var result = _validator.TestValidate(new AddMediaGenreCommand(Guid.NewGuid(), Guid.Empty));
        result.ShouldHaveValidationErrorFor(x => x.GenreId)
            .WithErrorMessage("Genre ID is required.");
    }
}
