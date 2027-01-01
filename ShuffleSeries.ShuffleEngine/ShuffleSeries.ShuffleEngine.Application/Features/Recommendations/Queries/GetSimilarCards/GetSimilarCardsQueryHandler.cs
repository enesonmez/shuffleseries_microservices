using ShuffleSeries.Shared.Core.Domain.ValueObjects;
using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;
using ShuffleSeries.ShuffleEngine.Application.Common.Models;
using ShuffleSeries.ShuffleEngine.Application.Common.Services;
using ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Responses;
using ShuffleSeries.ShuffleEngine.Domain.Enums;
using ShuffleSeries.ShuffleEngine.Domain.Exceptions;
using ShuffleSeries.ShuffleEngine.Domain.Models;

namespace ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Queries.GetSimilarCards;

public sealed class GetSimilarCardsQueryHandler(
    IShuffleCandidateIndex candidateIndex,
    IShuffleStoreGuard storeGuard,
    ShuffleCardDealer dealer)
{
    public async Task<ShuffleCardsResponse> Handle(GetSimilarCardsQuery query, CancellationToken cancellationToken)
    {
        var response = await storeGuard.ExecuteAsync(
            token => DealAsync(query, token),
            () => DealFromShowcase(query),
            cancellationToken);
        ShuffleCardMetrics.CountDrawn(response.Cards.Count);
        return response;
    }

    private async Task<ShuffleCardsResponse> DealAsync(GetSimilarCardsQuery query, CancellationToken cancellationToken)
    {
        // In-process index: this loop does not call Redis per iteration.
        foreach (var kind in Enum.GetValues<ShuffleMediaKind>())
        {
            var candidates = await candidateIndex.GetAsync(kind, cancellationToken);
            if (candidates.FirstOrDefault(c => c.Id == query.MediaId) is { } source)
            {
                return await dealer.DealAsync(CreateDeal(query, source, candidates), cancellationToken);
            }
        }

        throw new ShuffleItemNotFoundException(query.MediaId);
    }

    private ShuffleCardsResponse DealFromShowcase(GetSimilarCardsQuery query)
    {
        foreach (var kind in Enum.GetValues<ShuffleMediaKind>())
        {
            var showcase = candidateIndex.GetShowcase(kind);
            if (showcase.Titles.FirstOrDefault(c => c.Id == query.MediaId) is { } source)
            {
                return ShuffleCardDealer.DealFromShowcase(CreateDeal(query, source, candidates: []), [showcase]);
            }
        }

        throw new ShuffleItemNotFoundException(query.MediaId);
    }

    private static ShuffleDeal CreateDeal(
        GetSimilarCardsQuery query,
        ShuffleCandidate source,
        IReadOnlyList<ShuffleCandidate> candidates) =>
        new(
            query.UserId,
            query.Language,
            query.Count,
            candidates,
            new ShuffleFilter(CountryCode.Normalize(query.Country), query.PlatformIds, query.ExcludeIds.ToHashSet()),
            SimilarTo: source);
}
