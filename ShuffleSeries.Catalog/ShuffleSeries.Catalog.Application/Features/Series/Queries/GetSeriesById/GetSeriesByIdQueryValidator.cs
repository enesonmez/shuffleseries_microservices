using FluentValidation;
using ShuffleSeries.Shared.Core.Application.Validators;

namespace ShuffleSeries.Catalog.Application.Features.Series.Queries.GetSeriesById;

public sealed class GetSeriesByIdQueryValidator : AbstractValidator<GetSeriesByIdQuery>
{
    public GetSeriesByIdQueryValidator()
    {
        RuleFor(x => x.Country)
            .MustBeCountryCode();
    }
}
