namespace ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Responses;

public sealed record ShuffleEpisodeInfoResponse(
    Guid SeriesId,
    string SeriesTitle,
    int SeasonNumber,
    int EpisodeNumber);
