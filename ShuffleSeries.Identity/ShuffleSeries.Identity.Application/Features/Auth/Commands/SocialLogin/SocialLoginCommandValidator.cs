using FluentValidation;
using ShuffleSeries.Identity.Application.Common.Validators;

namespace ShuffleSeries.Identity.Application.Features.Auth.Commands.SocialLogin;

public sealed class SocialLoginCommandValidator : AbstractValidator<SocialLoginCommand>
{
    public SocialLoginCommandValidator()
    {
        RuleFor(x => x.Provider)
            .ApplySocialProviderRules();

        RuleFor(x => x.IdToken)
            .ApplyIdTokenRules();

        RuleFor(x => x.IpAddress)
            .MaximumLength(45)
            .When(x => !string.IsNullOrWhiteSpace(x.IpAddress));
    }
}
