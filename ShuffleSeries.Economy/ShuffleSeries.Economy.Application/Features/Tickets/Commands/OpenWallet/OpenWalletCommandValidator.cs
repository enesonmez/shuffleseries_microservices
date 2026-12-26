using FluentValidation;

namespace ShuffleSeries.Economy.Application.Features.Tickets.Commands.OpenWallet;

public sealed class OpenWalletCommandValidator : AbstractValidator<OpenWalletCommand>
{
    public OpenWalletCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
    }
}
