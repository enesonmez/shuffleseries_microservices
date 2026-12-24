namespace ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Responses;

public sealed record ShuffleExhaustedResponse(
    Guid? SuggestedMoodId,
    int SuggestedMoodCardCount,
    int OtherPlatformsCardCount);
