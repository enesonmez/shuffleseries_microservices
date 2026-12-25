namespace ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Queries.GetSimilarCards;

public sealed record GetSimilarCardsQuery(
    Guid MediaId,
    Guid UserId,
    string Language,
    string Country,
    int Count,
    Guid[] PlatformIds,
    Guid[] ExcludeIds);
