using ShuffleSeries.ShuffleEngine.Domain.Models;

namespace ShuffleSeries.ShuffleEngine.Application.Common.Models;

public sealed record ShuffleDeal(
    Guid UserId,
    string Language,
    int Count,
    IReadOnlyList<ShuffleCandidate> Candidates,
    ShuffleFilter Filter,
    ShuffleCandidate? SimilarTo = null,
    bool PreferShortEpisodes = false);
