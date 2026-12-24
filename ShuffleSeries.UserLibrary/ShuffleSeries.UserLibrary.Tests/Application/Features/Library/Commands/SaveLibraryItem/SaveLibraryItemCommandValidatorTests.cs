using FluentValidation.TestHelper;
using ShuffleSeries.UserLibrary.Application.Features.Library.Commands.SaveLibraryItem;
using ShuffleSeries.UserLibrary.Domain.Enums;

namespace ShuffleSeries.UserLibrary.Tests.Application.Features.Library.Commands.SaveLibraryItem;

public class SaveLibraryItemCommandValidatorTests
{
    private readonly SaveLibraryItemCommandValidator _validator = new();

    [Fact]
    public void ValidCommand_ShouldPass_WithOrWithoutMood()
    {
        var command = new SaveLibraryItemCommand(Guid.NewGuid(), Guid.NewGuid(), null, LibraryStatus.Watchlist);

        _validator.TestValidate(command).ShouldNotHaveAnyValidationErrors();
        _validator.TestValidate(command with { MoodId = Guid.NewGuid() }).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void EmptyIdentifiersAndUnknownList_ShouldFail()
    {
        var result = _validator.TestValidate(new SaveLibraryItemCommand(Guid.Empty, Guid.Empty, null, (LibraryStatus)9));

        result.ShouldHaveValidationErrorFor(x => x.UserId);
        result.ShouldHaveValidationErrorFor(x => x.MediaId);
        result.ShouldHaveValidationErrorFor(x => x.Status);
    }
}
