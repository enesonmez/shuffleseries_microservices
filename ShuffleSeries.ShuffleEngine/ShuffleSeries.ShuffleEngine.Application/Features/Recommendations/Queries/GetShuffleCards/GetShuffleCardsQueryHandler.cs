using ShuffleSeries.Shared.Core.Domain.ValueObjects;
using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;
using ShuffleSeries.ShuffleEngine.Application.Common.Models;
using ShuffleSeries.ShuffleEngine.Application.Common.Services;
using ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Responses;
using ShuffleSeries.ShuffleEngine.Domain.Enums;
using ShuffleSeries.ShuffleEngine.Domain.Exceptions;
using ShuffleSeries.ShuffleEngine.Domain.Models;

namespace ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Queries.GetShuffleCards;

public sealed class GetShuffleCardsQueryHandler(
    IShuffleCandidateIndex candidateIndex,
    IUserShuffleStateStore userStateStore,
    IShuffleStoreGuard storeGuard,
    ShuffleCardDealer dealer,
    TimeProvider timeProvider)
{
    public async Task<ShuffleCardsResponse> Handle(GetShuffleCardsQuery query, CancellationToken cancellationToken)
    {
        var response = await storeGuard.ExecuteAsync(
            token => DealAsync(query, token),
            () => DealFromShowcase(query),
            cancellationToken);
        ShuffleCardMetrics.CountDrawn(response.Cards.Count);
        return response;
    }

    private async Task<ShuffleCardsResponse> DealAsync(GetShuffleCardsQuery query, CancellationToken cancellationToken)
    {
        if (NeedsPremium(query))
        {
            // The subscription event reaches Redis before the user's token is renewed, so the stored entitlement wins over the claim.
            var entitlement = await userStateStore.GetEntitlementAsync(query.UserId, cancellationToken);
            EnsurePremium(entitlement?.IsCurrentlyPremium(timeProvider.GetUtcNow().UtcDateTime) ?? query.HasPremiumClaim);
        }

        if (query.Mode == ShuffleMode.SeriesEpisodes)
        {
            EnsureSeriesExists(query, await candidateIndex.GetAsync(ShuffleMediaKind.Series, cancellationToken));
        }

        var candidates = query.Mode == ShuffleMode.VipWeekend
            ?
            [
                .. await candidateIndex.GetAsync(ShuffleMediaKind.Movie, cancellationToken),
                .. await candidateIndex.GetAsync(ShuffleMediaKind.Series, cancellationToken)
            ]
            : await candidateIndex.GetAsync(KindOf(query.Mode), cancellationToken);

        return await dealer.DealAsync(CreateDeal(query, candidates), cancellationToken);
    }

    private ShuffleCardsResponse DealFromShowcase(GetShuffleCardsQuery query)
    {
        if (NeedsPremium(query))
        {
            EnsurePremium(query.HasPremiumClaim);
        }

        if (query.Mode == ShuffleMode.SeriesEpisodes)
        {
            EnsureSeriesExists(query, candidateIndex.GetShowcase(ShuffleMediaKind.Series).Titles);
        }

        ShuffleShowcase[] showcases = query.Mode == ShuffleMode.VipWeekend
            ? [candidateIndex.GetShowcase(ShuffleMediaKind.Movie), candidateIndex.GetShowcase(ShuffleMediaKind.Series)]
            : [candidateIndex.GetShowcase(KindOf(query.Mode))];

        return ShuffleCardDealer.DealFromShowcase(CreateDeal(query, candidates: []), showcases);
    }

    private static ShuffleDeal CreateDeal(GetShuffleCardsQuery query, IReadOnlyList<ShuffleCandidate> candidates) =>
        new(
            query.UserId,
            query.Language,
            query.Count,
            candidates,
            new ShuffleFilter(
                CountryCode.Normalize(query.Country),
                query.PlatformIds,
                query.ExcludeIds.ToHashSet(),
                query.MoodId,
                query.Year,
                query.MinRating,
                query.SeriesId,
                SafetyNetOnly: query.Mode == ShuffleMode.VipWeekend),
            PreferShortEpisodes: query.Mode == ShuffleMode.EpisodeRoulette);

    private static ShuffleMediaKind KindOf(ShuffleMode mode) => mode switch
    {
        ShuffleMode.Movies => ShuffleMediaKind.Movie,
        ShuffleMode.Series => ShuffleMediaKind.Series,
        _ => ShuffleMediaKind.StandaloneEpisode
    };

    private static bool NeedsPremium(GetShuffleCardsQuery query) =>
        query.Mode == ShuffleMode.VipWeekend || query.MinRating is not null;

    private static void EnsurePremium(bool isPremium)
    {
        if (!isPremium)
        {
            throw new PremiumRequiredException();
        }
    }

    private static void EnsureSeriesExists(GetShuffleCardsQuery query, IReadOnlyList<ShuffleCandidate> series)
    {
        if (!series.Any(s => s.Id == query.SeriesId))
        {
            throw new ShuffleItemNotFoundException(query.SeriesId.GetValueOrDefault());
        }
    }
}
