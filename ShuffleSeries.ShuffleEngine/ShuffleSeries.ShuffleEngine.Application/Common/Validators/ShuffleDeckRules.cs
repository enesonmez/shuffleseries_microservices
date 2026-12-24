using FluentValidation;
using ShuffleSeries.ShuffleEngine.Domain.Constants;

namespace ShuffleSeries.ShuffleEngine.Application.Common.Validators;

internal static class ShuffleDeckRules
{
    private const int MaxIds = 20;

    public static IRuleBuilderOptions<T, int> ValidCardCount<T>(this IRuleBuilder<T, int> rule) =>
        rule.InclusiveBetween(1, ShuffleDomainConstants.MaxCardsPerRequest)
            .WithMessage($"Count must be between 1 and {ShuffleDomainConstants.MaxCardsPerRequest}.");

    public static IRuleBuilderOptions<T, Guid[]> ValidIdList<T>(this IRuleBuilder<T, Guid[]> rule) =>
        rule.Must(ids => ids.Length <= MaxIds)
            .WithMessage($"{{PropertyName}} cannot contain more than {MaxIds} items.");
}
