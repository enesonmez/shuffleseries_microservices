using FluentValidation;

namespace ShuffleSeries.UserLibrary.Application.Features.Library.Queries.GetSavedTitles;

public sealed class GetSavedTitlesQueryValidator : AbstractValidator<GetSavedTitlesQuery>
{
    public GetSavedTitlesQueryValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
    }
}
