using FluentValidation;
using ShuffleSeries.Shared.Core.Application.Validators;

namespace ShuffleSeries.Catalog.Application.Features.Platforms.Queries.GetActivePlatforms;

public sealed class GetActivePlatformsQueryValidator : AbstractValidator<GetActivePlatformsQuery>
{
    public GetActivePlatformsQueryValidator()
    {
        RuleFor(x => x.Country)
            .MustBeCountryCode();
    }
}
