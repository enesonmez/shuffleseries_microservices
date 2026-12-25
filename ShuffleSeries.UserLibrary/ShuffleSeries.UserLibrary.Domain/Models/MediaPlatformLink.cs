namespace ShuffleSeries.UserLibrary.Domain.Models;

public sealed record MediaPlatformLink(Guid PlatformId, string CountryCode, string WebUrl, string? AppSchemeUrl);
