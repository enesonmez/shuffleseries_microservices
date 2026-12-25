using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using ShuffleSeries.Shared.Core.Application.Requests;
using ShuffleSeries.Shared.Core.Web.Extensions;
using ShuffleSeries.UserLibrary.Api.Contracts.Requests.Library;
using ShuffleSeries.UserLibrary.Application.Features.Library.Commands.RemoveLibraryItem;
using ShuffleSeries.UserLibrary.Application.Features.Library.Commands.SaveLibraryItem;
using ShuffleSeries.UserLibrary.Application.Features.Library.Queries.GetLibrary;
using ShuffleSeries.UserLibrary.Application.Features.Library.Responses;
using ShuffleSeries.UserLibrary.Domain.Enums;
using Wolverine;

namespace ShuffleSeries.UserLibrary.Api.Endpoints;

public static class LibraryEndpoints
{
    public static void MapLibraryEndpoints(this IEndpointRouteBuilder app)
    {
        // Any signed-in user, guests included: everyone manages only their own library, so there is no permission to check
        var group = app.MapGroup("api/library")
            .WithTags("Library")
            .RequireAuthorization();

        group.MapList("watchlist", "Watchlist", LibraryStatus.Watchlist);
        group.MapList("watched", "Watched", LibraryStatus.Watched);
    }

    private static void MapList(this RouteGroupBuilder group, string path, string name, LibraryStatus status)
    {
        group.MapGet($"/{path}", async (
                LibraryTypeFilter? type,
                int? page,
                int? pageSize,
                string? country,
                ClaimsPrincipal user,
                ILanguageContext language,
                IMessageBus bus,
                CancellationToken ct) =>
            {
                var query = new GetLibraryQuery(user.GetUserId(), status, language.CurrentLanguage, country ?? string.Empty)
                {
                    Kind = type is null or LibraryTypeFilter.all ? null : (LibraryMediaKind)type,
                    PageNumber = page ?? PaginationRequest.DefaultPageNumber,
                    PageSize = pageSize ?? PaginationRequest.DefaultPageSize
                };
                return Results.Ok(await bus.InvokeAsync<LibraryPageResponse>(query, ct));
            })
            .WithName($"Get{name}")
            .RequiresQueryParameter("country")
            .WithSummary($"Returns the user's {path}, most recently added first.")
            .Produces<LibraryPageResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesSecurityAndErrorProblems();

        group.MapPost($"/{path}", async (
                [FromBody] SaveToLibraryRequest request,
                ClaimsPrincipal user,
                IMessageBus bus,
                CancellationToken ct) =>
            {
                await bus.InvokeAsync(new SaveLibraryItemCommand(user.GetUserId(), request.MediaId, request.MoodId, status), ct);
                return Results.NoContent();
            })
            .WithName($"SaveTo{name}")
            .WithSummary($"Puts a title in the {path}. Moves it there when it is in the other list. Safe to repeat.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
            .ProducesSecurityAndErrorProblems();

        group.MapDelete($"/{path}/{{mediaId:guid}}", async (
                Guid mediaId,
                ClaimsPrincipal user,
                IMessageBus bus,
                CancellationToken ct) =>
            {
                await bus.InvokeAsync(new RemoveLibraryItemCommand(user.GetUserId(), mediaId, status), ct);
                return Results.NoContent();
            })
            .WithName($"RemoveFrom{name}")
            .WithSummary($"Removes a title from the {path}. Does nothing when it is not there. Safe to repeat.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesSecurityAndErrorProblems();
    }
}
