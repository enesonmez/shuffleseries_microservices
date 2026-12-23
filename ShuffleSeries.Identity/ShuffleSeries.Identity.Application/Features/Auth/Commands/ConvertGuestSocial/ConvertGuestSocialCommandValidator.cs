using FluentValidation;
using ShuffleSeries.Identity.Application.Common.Validators;

namespace ShuffleSeries.Identity.Application.Features.Auth.Commands.ConvertGuestSocial;

public sealed class ConvertGuestSocialCommandValidator : AbstractValidator<ConvertGuestSocialCommand>
{
    public ConvertGuestSocialCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty().WithMessage("User ID is required.");

        RuleFor(x => x.Provider)
            .ApplySocialProviderRules();

        RuleFor(x => x.IdToken)
            .ApplyIdTokenRules();

        RuleFor(x => x.IpAddress)
            .MaximumLength(45)
            .When(x => !string.IsNullOrWhiteSpace(x.IpAddress));
    }
}
