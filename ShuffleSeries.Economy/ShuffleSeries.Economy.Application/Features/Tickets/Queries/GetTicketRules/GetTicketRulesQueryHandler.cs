using ShuffleSeries.Economy.Application.Features.Tickets.Responses;
using ShuffleSeries.Economy.Domain.Repositories;

namespace ShuffleSeries.Economy.Application.Features.Tickets.Queries.GetTicketRules;

public sealed class GetTicketRulesQueryHandler(ITicketRulesRepository rulesRepository)
{
    public async Task<TicketRulesResponse> Handle(GetTicketRulesQuery _, CancellationToken cancellationToken)
    {
        var rules = await rulesRepository.GetCurrentAsync(cancellationToken);

        return new TicketRulesResponse(
            rules.GuestTickets,
            rules.HoneymoonDays,
            rules.DailyTickets,
            rules.RatingsPerReward,
            rules.TicketsPerReward,
            rules.MaxRatingTicketsPerDay);
    }
}
