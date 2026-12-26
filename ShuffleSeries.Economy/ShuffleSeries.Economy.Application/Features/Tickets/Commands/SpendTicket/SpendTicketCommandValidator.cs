using FluentValidation;

namespace ShuffleSeries.Economy.Application.Features.Tickets.Commands.SpendTicket;

public sealed class SpendTicketCommandValidator : AbstractValidator<SpendTicketCommand>
{
    public SpendTicketCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty();
    }
}
