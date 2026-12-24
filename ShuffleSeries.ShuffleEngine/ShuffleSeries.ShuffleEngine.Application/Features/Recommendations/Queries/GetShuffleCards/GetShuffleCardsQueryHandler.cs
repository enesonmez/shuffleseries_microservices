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
    ShuffleCardDealer dealer,
    TimeProvider timeProvider)
{
    public async Task<ShuffleCardsResponse> Handle(GetShuffleCardsQuery query, CancellationToken cancellationToken)
    {
        if (query.Mode == ShuffleMode.VipWeekend || query.MinRating is not null)
        {
            await EnsurePremiumAsync(query, cancellationToken);
        }

        var candidates = await GetCandidatesAsync(query, cancellationToken);
        var filter = new ShuffleFilter(
            query.PlatformIds,
            query.ExcludeIds.ToHashSet(),
            query.MoodId,
            query.Year,
            query.MinRating,
            query.SeriesId,
            SafetyNetOnly: query.Mode == ShuffleMode.VipWeekend);

        return await dealer.DealAsync(
            new ShuffleDeal(
                query.UserId,
                query.Language,
                query.Count,
                candidates,
                filter,
                PreferShortEpisodes: query.Mode == ShuffleMode.EpisodeRoulette),
            cancellationToken);
    }

    // The subscription event reaches Redis before the user's token is renewed, so the stored entitlement wins over the claim.
    private async Task EnsurePremiumAsync(GetShuffleCardsQuery query, CancellationToken cancellationToken)
    {
        var entitlement = await userStateStore.GetEntitlementAsync(query.UserId, cancellationToken);
        var isPremium = entitlement?.IsCurrentlyPremium(timeProvider.GetUtcNow().UtcDateTime) ?? query.HasPremiumClaim;
        if (!isPremium)
        {
            throw new PremiumRequiredException();
        }
    }

    private async Task<IReadOnlyList<ShuffleCandidate>> GetCandidatesAsync(
        GetShuffleCardsQuery query,
        CancellationToken cancellationToken)
    {
        switch (query.Mode)
        {
            case ShuffleMode.Movies:
                return await candidateIndex.GetAsync(ShuffleMediaKind.Movie, cancellationToken);

            case ShuffleMode.Series:
                return await candidateIndex.GetAsync(ShuffleMediaKind.Series, cancellationToken);

            case ShuffleMode.VipWeekend:
                return
                [
                    .. await candidateIndex.GetAsync(ShuffleMediaKind.Movie, cancellationToken),
                    .. await candidateIndex.GetAsync(ShuffleMediaKind.Series, cancellationToken)
                ];

            case ShuffleMode.SeriesEpisodes:
                var series = await candidateIndex.GetAsync(ShuffleMediaKind.Series, cancellationToken);
                if (!series.Any(s => s.Id == query.SeriesId))
                {
                    throw new ShuffleItemNotFoundException(query.SeriesId.GetValueOrDefault());
                }

                break;
        }

        return await candidateIndex.GetAsync(ShuffleMediaKind.StandaloneEpisode, cancellationToken);
    }
}
