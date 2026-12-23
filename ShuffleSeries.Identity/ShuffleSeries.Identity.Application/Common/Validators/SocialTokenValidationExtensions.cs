using FluentValidation;

namespace ShuffleSeries.Identity.Application.Common.Validators;

public static class SocialTokenValidationExtensions
{
    public static IRuleBuilderOptions<T, string> ApplySocialProviderRules<T>(this IRuleBuilder<T, string> ruleBuilder) =>
        ruleBuilder
            .NotEmpty().WithMessage("Provider is required.")
            .Must(p => string.Equals(p, "Google", StringComparison.OrdinalIgnoreCase) || string.Equals(p, "Apple", StringComparison.OrdinalIgnoreCase))
                .WithMessage("Only 'Google' and 'Apple' providers are supported.");

    public static IRuleBuilderOptions<T, string> ApplyIdTokenRules<T>(this IRuleBuilder<T, string> ruleBuilder) =>
        ruleBuilder
            .NotEmpty().WithMessage("ID token is required.")
            .MaximumLength(8192).WithMessage("ID token cannot exceed 8192 characters.");
}
