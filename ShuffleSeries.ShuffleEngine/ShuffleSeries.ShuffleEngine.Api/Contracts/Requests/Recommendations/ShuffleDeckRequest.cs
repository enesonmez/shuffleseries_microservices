namespace ShuffleSeries.ShuffleEngine.Api.Contracts.Requests.Recommendations;

/// <summary>Query parameters shared by every card endpoint. Lists are sent as repeated keys.</summary>
/// <param name="Count">Cards to draw, 1-5. Defaults to 1.</param>
/// <param name="PlatformIds">Only titles on these platforms. Empty means any platform.</param>
/// <param name="ExcludeIds">Cards the client already holds, so a prefetch never repeats them.</param>
public sealed record ShuffleDeckRequest(int? Count, Guid[]? PlatformIds, Guid[]? ExcludeIds);
