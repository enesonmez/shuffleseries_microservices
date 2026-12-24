using FluentValidation;

namespace ShuffleSeries.UserLibrary.Application.Features.Library.Commands.SaveLibraryItem;

public sealed class SaveLibraryItemCommandValidator : AbstractValidator<SaveLibraryItemCommand>
{
    public SaveLibraryItemCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.MediaId).NotEmpty();
        RuleFor(x => x.Status).IsInEnum();
    }
}
