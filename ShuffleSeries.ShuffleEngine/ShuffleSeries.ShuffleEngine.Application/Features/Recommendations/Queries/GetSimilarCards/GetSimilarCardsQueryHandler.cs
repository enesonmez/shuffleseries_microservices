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
    ShuffleCardDealer dealer)
{
    public async Task<ShuffleCardsResponse> Handle(GetSimilarCardsQuery query, CancellationToken cancellationToken)
    {
        // In-process index: this loop does not call Redis per iteration.
        foreach (var kind in Enum.GetValues<ShuffleMediaKind>())
        {
            var candidates = await candidateIndex.GetAsync(kind, cancellationToken);
            if (candidates.FirstOrDefault(c => c.Id == query.MediaId) is { } source)
            {
                var filter = new ShuffleFilter(query.PlatformIds, query.ExcludeIds.ToHashSet());
                return await dealer.DealAsync(
                    new ShuffleDeal(query.UserId, query.Language, query.Count, candidates, filter, SimilarTo: source),
                    cancellationToken);
            }
        }

        throw new ShuffleItemNotFoundException(query.MediaId);
    }
}
