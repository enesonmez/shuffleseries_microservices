using System.Security.Claims;
using ShuffleSeries.Economy.Application.Features.Tickets.Commands.OpenWallet;
using ShuffleSeries.Economy.Application.Features.Tickets.Queries.GetTicketRules;
using ShuffleSeries.Economy.Application.Features.Tickets.Responses;
using ShuffleSeries.Shared.Core.Domain.Constants;
using ShuffleSeries.Shared.Core.Web.Extensions;
using Wolverine;

namespace ShuffleSeries.Economy.Api.Endpoints;

public static class TicketEndpoints
{
    public static void MapTicketEndpoints(this IEndpointRouteBuilder app)
    {
        // Any signed-in user, guests included: everyone reads only their own tickets, so there is no permission to check
        var group = app.MapGroup("api/tickets")
            .WithTags("Tickets")
            .RequireAuthorization();

        group.MapGet("/balance", async (ClaimsPrincipal user, IMessageBus bus, CancellationToken ct) =>
            {
                var command = new OpenWalletCommand(user.GetUserId(), user.IsGuest(), user.HasPermission(SystemPermissions.ShuffleVip));
                return Results.Ok(await bus.InvokeAsync<TicketBalanceResponse>(command, ct));
            })
            .WithName("GetTicketBalance")
            .WithSummary("Returns the user's tickets. The first call opens the wallet and starts the honeymoon of an account.")
            .Produces<TicketBalanceResponse>(StatusCodes.Status200OK)
            .ProducesSecurityAndErrorProblems();

        group.MapGet("/rules", async (IMessageBus bus, CancellationToken ct) =>
                Results.Ok(await bus.InvokeAsync<TicketRulesResponse>(new GetTicketRulesQuery(), ct)))
            .WithName("GetTicketRules")
            .WithSummary("Returns the numbers of the ticket economy, so that clients do not keep a copy of them.")
            .Produces<TicketRulesResponse>(StatusCodes.Status200OK)
            .ProducesSecurityAndErrorProblems();
    }
}
