using ShuffleSeries.Economy.Application.Common.Services;
using ShuffleSeries.Economy.Application.Features.Tickets.Responses;
using ShuffleSeries.Economy.Domain.Entities;
using ShuffleSeries.Economy.Domain.Enums;
using ShuffleSeries.Economy.Domain.Repositories;
using ShuffleSeries.Shared.Core.Domain.Repositories;

namespace ShuffleSeries.Economy.Application.Features.Tickets.Commands.SpendTicket;

public sealed class SpendTicketCommandHandler(
    TicketWalletProvider walletProvider,
    ITicketWalletRepository wallets,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<SpendTicketResponse> Handle(SpendTicketCommand request, CancellationToken cancellationToken)
    {
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var wallet = await walletProvider.GetCurrentAsync(request.UserId, request.IsGuest, request.IsPremium, nowUtc, cancellationToken);

        // Free cards leave no key, so there is none to look for
        var spent = !wallet.IsUnlimitedAt(nowUtc) && await wallets.HasSpentAsync(request.UserId, request.IdempotencyKey, cancellationToken);
        if (!spent)
        {
            var result = wallet.TrySpend(nowUtc);
            spent = result != TicketSpendResult.Insufficient;

            if (result == TicketSpendResult.Charged)
            {
                wallets.AddSpend(new TicketSpend(request.UserId, request.IdempotencyKey, nowUtc));
            }
        }

        // One transaction for the wallet and the key: either both are written or neither
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new SpendTicketResponse(spent, TicketBalanceResponse.From(wallet, nowUtc));
    }
}
