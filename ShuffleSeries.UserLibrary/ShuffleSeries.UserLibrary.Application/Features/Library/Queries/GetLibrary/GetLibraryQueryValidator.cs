using FluentValidation;

namespace ShuffleSeries.UserLibrary.Application.Features.Library.Queries.GetLibrary;

public sealed class GetLibraryQueryValidator : AbstractValidator<GetLibraryQuery>
{
    public GetLibraryQueryValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Kind).IsInEnum();
    }
}
