using FluentValidation;

namespace ShuffleSeries.UserLibrary.Application.Features.Library.Commands.RemoveLibraryItem;

public sealed class RemoveLibraryItemCommandValidator : AbstractValidator<RemoveLibraryItemCommand>
{
    public RemoveLibraryItemCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.MediaId).NotEmpty();
        RuleFor(x => x.Status).IsInEnum();
    }
}
