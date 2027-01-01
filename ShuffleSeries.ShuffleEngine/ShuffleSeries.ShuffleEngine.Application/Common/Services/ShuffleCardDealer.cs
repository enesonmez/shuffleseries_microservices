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
public sealed class ShuffleCardDealer(IShufflePoolStore poolStore, IUserShuffleStateStore userStateStore, ILibraryClient library)
{
    // The in-process index may still list a title that was deleted seconds ago, so a few extra cards are drawn.
    private const int SpareCards = 2;

    public async Task<ShuffleCardsResponse> DealAsync(ShuffleDeal deal, CancellationToken cancellationToken)
    {
        var cooldownTask = userStateStore.GetActiveCooldownIdsAsync(deal.UserId, cancellationToken);
        var tastesTask = userStateStore.GetFeatureVectorAsync(deal.UserId, cancellationToken);
        var savedTask = library.GetSavedTitleIdsAsync(cancellationToken);
        await Task.WhenAll(cooldownTask, tastesTask, savedTask);
        var tastes = await tastesTask;

        var excludedIds = new HashSet<Guid>(deal.Filter.ExcludedIds);
        excludedIds.UnionWith(await cooldownTask);

        // Cold start (PRD 6.3): the very first deck comes from proven titles only. Saved titles do not end it.
        var isFirstDeck = excludedIds.Count == 0 && !tastes.HasRatings;

        excludedIds.UnionWith(await savedTask);
        var filter = deal.Filter with { ExcludedIds = excludedIds };
        var drawn = isFirstDeck ? Draw(deal, filter with { SafetyNetOnly = true }, tastes) : [];
        if (drawn.Count < deal.Count)
        {
            drawn = Draw(deal, filter, tastes);
        }

        var cards = await LoadCardsAsync(drawn, deal, cancellationToken);
        return new ShuffleCardsResponse(cards, cards.Count == 0 ? DescribeExhaustion(deal, filter) : null);
    }

    /// <summary>
    /// Deals from what this pod remembers. Filters still apply, but cooldown, tastes and saved titles are skipped.
    /// </summary>
    public static ShuffleCardsResponse DealFromShowcase(ShuffleDeal deal, IReadOnlyList<ShuffleShowcase> showcases)
    {
        var featured = deal with { Candidates = [.. showcases.SelectMany(s => s.Featured)] };
        var cards = Draw(featured, deal.Filter, UserFeatureVector.Empty(deal.UserId, DateTime.MinValue))
            .Take(deal.Count)
            .Select(c => ToCard(c.Id, showcases, deal))
            .ToList();

        return new ShuffleCardsResponse(
            cards,
            cards.Count == 0 ? DescribeExhaustion(featured, deal.Filter) : null,
            IsFallback: true);
    }

    private static ShuffleCardResponse ToCard(Guid id, IReadOnlyList<ShuffleShowcase> showcases, ShuffleDeal deal)
    {
        var showcase = showcases.First(s => s.Media.ContainsKey(id) || s.Episodes.ContainsKey(id));
        return showcase.Media.TryGetValue(id, out var media)
            ? media.ToCard(deal.Language, deal.Filter.CountryCode)
            : showcase.Episodes[id].ToCard(deal.Language, deal.Filter.CountryCode);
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
            ? (await poolStore.GetEpisodesByIdsAsync(ids, cancellationToken)).Select(e => e.ToCard(deal.Language, deal.Filter.CountryCode))
            : (await poolStore.GetMediaByIdsAsync(ids, cancellationToken)).Select(m => m.ToCard(deal.Language, deal.Filter.CountryCode));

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
