namespace ShuffleSeries.UserLibrary.Application.Features.Library.Responses;

public sealed record SavedTitlesResponse(IReadOnlyList<Guid> WatchlistIds, IReadOnlyList<Guid> WatchedIds);
