using FluentValidation.TestHelper;
using ShuffleSeries.Catalog.Application.Features.Genres.Commands.DeleteGenre;

namespace ShuffleSeries.Catalog.Tests.Application.Features.Genres.Commands.DeleteGenre;

public class DeleteGenreCommandValidatorTests
{
    private readonly DeleteGenreCommandValidator _validator = new();

    [Fact]
    public void Should_NotHaveAnyError_When_CommandIsValid()
    {
        var result = _validator.TestValidate(new DeleteGenreCommand(Guid.NewGuid()));
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Should_HaveError_When_IdIsEmpty()
    {
        var result = _validator.TestValidate(new DeleteGenreCommand(Guid.Empty));
        result.ShouldHaveValidationErrorFor(x => x.Id)
            .WithErrorMessage("Genre ID is required.");
    }
}
