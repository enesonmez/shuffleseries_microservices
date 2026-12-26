using ShuffleSeries.Economy.Application.Common.Services;
using ShuffleSeries.Economy.Application.Features.Tickets.Responses;
using ShuffleSeries.Shared.Core.Domain.Repositories;

namespace ShuffleSeries.Economy.Application.Features.Tickets.Commands.OpenWallet;

public sealed class OpenWalletCommandHandler(
    TicketWalletProvider walletProvider,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<TicketBalanceResponse> Handle(OpenWalletCommand request, CancellationToken cancellationToken)
    {
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;

        var wallet = await walletProvider.GetCurrentAsync(request.UserId, request.IsGuest, request.IsPremium, nowUtc, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return TicketBalanceResponse.From(wallet, nowUtc);
    }
}
