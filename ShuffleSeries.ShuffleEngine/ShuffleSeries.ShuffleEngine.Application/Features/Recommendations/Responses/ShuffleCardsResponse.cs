namespace ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Responses;

/// <param name="Cards">Drawn cards, in the order to show them. Fewer than requested when the pool runs low.</param>
/// <param name="Exhausted">Only set when there are no cards left: what the user can loosen to get more.</param>
public sealed record ShuffleCardsResponse(
    IReadOnlyList<ShuffleCardResponse> Cards,
    ShuffleExhaustedResponse? Exhausted);
