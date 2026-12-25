using FluentValidation;
using ShuffleSeries.ShuffleEngine.Application.Common.Validators;
using ShuffleSeries.Shared.Core.Application.Validators;

namespace ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Queries.GetSimilarCards;

public sealed class GetSimilarCardsQueryValidator : AbstractValidator<GetSimilarCardsQuery>
{
    public GetSimilarCardsQueryValidator()
    {
        RuleFor(x => x.Country).MustBeCountryCode();
        RuleFor(x => x.Count).ValidCardCount();
        RuleFor(x => x.PlatformIds).ValidIdList();
        RuleFor(x => x.ExcludeIds).ValidIdList();
    }
}
