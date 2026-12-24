namespace ShuffleSeries.UserLibrary.Api.Contracts.Requests.Library;

/// <param name="MediaId">A movie, a series or a standalone episode.</param>
/// <param name="MoodId">The mood the user was browsing, if any. Ignored when it is not one of the title's moods.</param>
public sealed record SaveToLibraryRequest(Guid MediaId, Guid? MoodId);
