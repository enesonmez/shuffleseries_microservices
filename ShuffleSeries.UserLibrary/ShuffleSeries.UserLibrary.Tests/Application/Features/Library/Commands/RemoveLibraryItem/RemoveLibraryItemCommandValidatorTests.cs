using FluentValidation.TestHelper;
using ShuffleSeries.UserLibrary.Application.Features.Library.Commands.RemoveLibraryItem;
using ShuffleSeries.UserLibrary.Domain.Enums;

namespace ShuffleSeries.UserLibrary.Tests.Application.Features.Library.Commands.RemoveLibraryItem;

public class RemoveLibraryItemCommandValidatorTests
{
    private readonly RemoveLibraryItemCommandValidator _validator = new();

    [Fact]
    public void ValidCommand_ShouldPass() =>
        _validator.TestValidate(new RemoveLibraryItemCommand(Guid.NewGuid(), Guid.NewGuid(), LibraryStatus.Watched))
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void EmptyIdentifiersAndUnknownList_ShouldFail()
    {
        var result = _validator.TestValidate(new RemoveLibraryItemCommand(Guid.Empty, Guid.Empty, 0));

        result.ShouldHaveValidationErrorFor(x => x.UserId);
        result.ShouldHaveValidationErrorFor(x => x.MediaId);
        result.ShouldHaveValidationErrorFor(x => x.Status);
    }
}
