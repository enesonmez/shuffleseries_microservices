using FluentValidation;
using ShuffleSeries.Shared.Core.Application.Validators;

namespace ShuffleSeries.Catalog.Application.Features.Episodes.Queries.GetEpisodeById;

public sealed class GetEpisodeByIdQueryValidator : AbstractValidator<GetEpisodeByIdQuery>
{
    public GetEpisodeByIdQueryValidator()
    {
        RuleFor(x => x.Country)
            .MustBeCountryCode();
    }
}
