using FluentValidation;
using ShuffleSeries.ShuffleEngine.Application.Common.Validators;
using ShuffleSeries.Shared.Core.Application.Validators;

namespace ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Queries.GetShuffleCards;

public sealed class GetShuffleCardsQueryValidator : AbstractValidator<GetShuffleCardsQuery>
{
    public GetShuffleCardsQueryValidator()
    {
        RuleFor(x => x.Country).MustBeCountryCode();
        RuleFor(x => x.Count).ValidCardCount();
        RuleFor(x => x.PlatformIds).ValidIdList();
        RuleFor(x => x.ExcludeIds).ValidIdList();

        RuleFor(x => x.MoodId)
            .NotEqual(Guid.Empty).WithMessage("MoodId cannot be empty.");

        RuleFor(x => x.MinRating)
            .InclusiveBetween(0, 10).WithMessage("MinRating must be between 0 and 10.");

        RuleFor(x => x.Year)
            .InclusiveBetween(1888, 2100).WithMessage("Year must be between 1888 and 2100.");
    }
}
