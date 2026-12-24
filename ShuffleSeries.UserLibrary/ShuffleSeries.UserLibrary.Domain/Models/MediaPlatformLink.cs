namespace ShuffleSeries.UserLibrary.Domain.Models;

public sealed record MediaPlatformLink(Guid PlatformId, string WebUrl, string? AppSchemeUrl);
