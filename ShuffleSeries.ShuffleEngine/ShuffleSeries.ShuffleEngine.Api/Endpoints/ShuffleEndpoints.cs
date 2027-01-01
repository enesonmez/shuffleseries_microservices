using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using ShuffleSeries.Shared.Core.Domain.Constants;
using ShuffleSeries.Shared.Core.Web.Extensions;
using ShuffleSeries.ShuffleEngine.Api.Contracts.Requests.Recommendations;
using ShuffleSeries.ShuffleEngine.Api.Contracts.Requests.Swipes;
using ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Queries.GetShuffleCards;
using ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Queries.GetSimilarCards;
using ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Responses;
using ShuffleSeries.ShuffleEngine.Application.Features.Swipes.Commands.RecordSwipe;
using ShuffleSeries.ShuffleEngine.Application.Features.Swipes.Responses;
using ShuffleSeries.ShuffleEngine.Domain.Enums;
using Wolverine;

namespace ShuffleSeries.ShuffleEngine.Api.Endpoints;

public static class ShuffleEndpoints
{
    private const int DefaultCount = 1;

    [SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters", Justification = "Lambda parameters are query parameters and injected services. Grouping them would rename query parameters in the OpenAPI schema clients generate types from.")]
    public static void MapShuffleEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("api/shuffle")
            .WithTags("Shuffle")
            .RequireAuthorization(SystemPolicies.CanExecuteBasicShuffle)
            .AddEndpointFilter(async (context, next) =>
            {
                // Every draw is random and personal, so no client or proxy may replay it.
                context.HttpContext.Response.Headers.CacheControl = "no-store";
                return await next(context);
            });

        group.MapGet("/movies", async (
                [AsParameters] ShuffleDeckRequest deck,
                Guid? moodId,
                double? minRating,
                int? year,
                ClaimsPrincipal user,
                ILanguageContext language,
                IMessageBus bus,
                CancellationToken ct) =>
            {
                var query = CreateQuery(ShuffleMode.Movies, deck, user, language) with
                {
                    MoodId = moodId,
                    MinRating = minRating,
                    Year = year
                };
                return Results.Ok(await bus.InvokeAsync<ShuffleCardsResponse>(query, ct));
            })
            .WithName("ShuffleMovies")
            .WithSummary("Draws movie cards (Movie Night). minRating needs Premium.")
            .ProducesCards();

        group.MapGet("/series", async (
                [AsParameters] ShuffleDeckRequest deck,
                Guid? moodId,
                double? minRating,
                ClaimsPrincipal user,
                ILanguageContext language,
                IMessageBus bus,
                CancellationToken ct) =>
            {
                var query = CreateQuery(ShuffleMode.Series, deck, user, language) with { MoodId = moodId, MinRating = minRating };
                return Results.Ok(await bus.InvokeAsync<ShuffleCardsResponse>(query, ct));
            })
            .WithName("ShuffleSeries")
            .WithSummary("Draws series cards (Series Discovery). minRating needs Premium.")
            .ProducesCards();

        group.MapGet("/episodes/roulette", async (
                [AsParameters] ShuffleDeckRequest deck,
                Guid? moodId,
                double? minRating,
                ClaimsPrincipal user,
                ILanguageContext language,
                IMessageBus bus,
                CancellationToken ct) =>
            {
                var query = CreateQuery(ShuffleMode.EpisodeRoulette, deck, user, language) with { MoodId = moodId, MinRating = minRating };
                return Results.Ok(await bus.InvokeAsync<ShuffleCardsResponse>(query, ct));
            })
            .WithName("ShuffleEpisodeRoulette")
            .WithSummary("Draws standalone episodes, preferring 20-45 minutes. minRating needs Premium.")
            .ProducesCards();

        group.MapGet("/series/{seriesId:guid}/episodes", async (
                Guid seriesId,
                [AsParameters] ShuffleDeckRequest deck,
                ClaimsPrincipal user,
                ILanguageContext language,
                IMessageBus bus,
                CancellationToken ct) =>
            {
                var query = CreateQuery(ShuffleMode.SeriesEpisodes, deck, user, language) with { SeriesId = seriesId };
                return Results.Ok(await bus.InvokeAsync<ShuffleCardsResponse>(query, ct));
            })
            .WithName("ShuffleSeriesEpisodes")
            .WithSummary("Draws standalone episodes of a single series.")
            .ProducesCards()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/similar/{mediaId:guid}", async (
                Guid mediaId,
                [AsParameters] ShuffleDeckRequest deck,
                ClaimsPrincipal user,
                ILanguageContext language,
                IMessageBus bus,
                CancellationToken ct) =>
            {
                var query = new GetSimilarCardsQuery(
                    mediaId,
                    user.GetUserId(),
                    language.CurrentLanguage,
                    deck.Country ?? string.Empty,
                    deck.Count ?? DefaultCount,
                    deck.PlatformIds ?? [],
                    deck.ExcludeIds ?? []);
                return Results.Ok(await bus.InvokeAsync<ShuffleCardsResponse>(query, ct));
            })
            .WithName("ShuffleSimilar")
            .WithSummary("Draws titles that share a mood with the given movie, series or episode.")
            .ProducesCards()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/vip-weekend", async (
                [AsParameters] ShuffleDeckRequest deck,
                ClaimsPrincipal user,
                ILanguageContext language,
                IMessageBus bus,
                CancellationToken ct) =>
            {
                var query = CreateQuery(ShuffleMode.VipWeekend, deck, user, language);
                return Results.Ok(await bus.InvokeAsync<ShuffleCardsResponse>(query, ct));
            })
            .WithName("ShuffleVipWeekend")
            .WithSummary("Draws guaranteed masterpieces for Premium members.")
            .ProducesCards();

        group.MapPost("/swipe-action", async (
                [FromBody] SwipeActionRequest request,
                ClaimsPrincipal user,
                IMessageBus bus,
                CancellationToken ct) =>
            {
                var command = new RecordSwipeCommand(
                    user.GetUserId(),
                    request.IdempotencyKey,
                    request.MediaId,
                    request.Action,
                    request.NewCardShown);
                return Results.Ok(await bus.InvokeAsync<SwipeActionResponse>(command, ct));
            })
            .WithName("SwipeAction")
            .WithSummary("Reports a swipe. Takes one ticket when a new card was shown. Safe to repeat with the same key.")
            .Produces<SwipeActionResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesSecurityAndErrorProblems()
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
    }

    private static GetShuffleCardsQuery CreateQuery(
        ShuffleMode mode,
        ShuffleDeckRequest deck,
        ClaimsPrincipal user,
        ILanguageContext language) =>
        new(
            mode,
            user.GetUserId(),
            user.HasPermission(SystemPermissions.ShuffleVip),
            language.CurrentLanguage,
            deck.Country ?? string.Empty,
            deck.Count ?? DefaultCount,
            deck.PlatformIds ?? [],
            deck.ExcludeIds ?? []);

    private static RouteHandlerBuilder ProducesCards(this RouteHandlerBuilder builder) =>
        builder
            .Produces<ShuffleCardsResponse>(StatusCodes.Status200OK)
            .RequiresQueryParameter("country")
            .ProducesValidationProblem()
            .ProducesSecurityAndErrorProblems()
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
}
