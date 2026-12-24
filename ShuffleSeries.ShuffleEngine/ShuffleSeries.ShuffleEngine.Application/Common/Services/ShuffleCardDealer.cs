using ShuffleSeries.ShuffleEngine.Application.Common.Extensions;
using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;
using ShuffleSeries.ShuffleEngine.Application.Common.Models;
using ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Responses;
using ShuffleSeries.ShuffleEngine.Domain.Enums;
using ShuffleSeries.ShuffleEngine.Domain.Models;
using ShuffleSeries.ShuffleEngine.Domain.Services;

namespace ShuffleSeries.ShuffleEngine.Application.Common.Services;

/// <summary>
/// Turns a filtered pool into localized cards for one user. Reads only: tickets and cooldowns change when a card is swiped.
/// </summary>
public sealed class ShuffleCardDealer(IShufflePoolStore poolStore, IUserShuffleStateStore userStateStore)
{
    // The in-process index may still list a title that was deleted seconds ago, so a few extra cards are drawn.
    private const int SpareCards = 2;

    public async Task<ShuffleCardsResponse> DealAsync(ShuffleDeal deal, CancellationToken cancellationToken)
    {
        var cooldownTask = userStateStore.GetActiveCooldownIdsAsync(deal.UserId, cancellationToken);
        var tastesTask = userStateStore.GetFeatureVectorAsync(deal.UserId, cancellationToken);
        await Task.WhenAll(cooldownTask, tastesTask);
        var tastes = await tastesTask;

        var excludedIds = new HashSet<Guid>(deal.Filter.ExcludedIds);
        excludedIds.UnionWith(await cooldownTask);
        var filter = deal.Filter with { ExcludedIds = excludedIds };

        // Cold start (PRD 6.3): the very first deck comes from proven titles only.
        var isFirstDeck = excludedIds.Count == 0 && !tastes.HasRatings;
        var drawn = isFirstDeck ? Draw(deal, filter with { SafetyNetOnly = true }, tastes) : [];
        if (drawn.Count < deal.Count)
        {
            drawn = Draw(deal, filter, tastes);
        }

        var cards = await LoadCardsAsync(drawn, deal, cancellationToken);
        return new ShuffleCardsResponse(cards, cards.Count == 0 ? DescribeExhaustion(deal, filter) : null);
    }

    private static List<ShuffleCandidate> Draw(ShuffleDeal deal, ShuffleFilter filter, UserFeatureVector tastes) =>
        ShuffleCardSelector.Draw(
            deal.Candidates,
            filter,
            tastes,
            deal.Count + SpareCards,
            Random.Shared,
            deal.SimilarTo,
            deal.PreferShortEpisodes);

    private async Task<List<ShuffleCardResponse>> LoadCardsAsync(
        List<ShuffleCandidate> drawn,
        ShuffleDeal deal,
        CancellationToken cancellationToken)
    {
        if (drawn.Count == 0)
        {
            return [];
        }

        var ids = drawn.ConvertAll(c => c.Id);
        var cards = drawn[0].Kind == ShuffleMediaKind.StandaloneEpisode
            ? (await poolStore.GetEpisodesByIdsAsync(ids, cancellationToken)).Select(e => e.ToCard(deal.Language))
            : (await poolStore.GetMediaByIdsAsync(ids, cancellationToken)).Select(m => m.ToCard(deal.Language));

        return [.. cards.Take(deal.Count)];
    }

    private static ShuffleExhaustedResponse DescribeExhaustion(ShuffleDeal deal, ShuffleFilter filter)
    {
        var mood = filter.MoodId is { } moodId ? NearestMoodFinder.Find(deal.Candidates, moodId, filter) : null;

        var anyPlatform = filter with { PlatformIds = [] };
        var otherPlatforms = filter.PlatformIds.Length == 0
            ? 0
            : deal.Candidates.Count(c =>
                anyPlatform.Matches(c) &&
                (deal.SimilarTo is null || ShuffleCardSelector.CalculateSimilarity(deal.SimilarTo, c) > 0));

        return new ShuffleExhaustedResponse(mood?.MoodId, mood?.AvailableCards ?? 0, otherPlatforms);
    }
}
