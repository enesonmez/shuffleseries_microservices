namespace ShuffleSeries.UserLibrary.Application.Features.Library.Responses;

public sealed record LibraryPlatformResponse(Guid PlatformId, string WebUrl, string? AppSchemeUrl);
