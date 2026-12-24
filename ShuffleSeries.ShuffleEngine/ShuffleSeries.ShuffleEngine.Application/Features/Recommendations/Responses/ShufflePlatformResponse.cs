namespace ShuffleSeries.ShuffleEngine.Application.Features.Recommendations.Responses;

public sealed record ShufflePlatformResponse(
    Guid PlatformId,
    string Name,
    string Slug,
    string LogoUrl,
    string WebUrl,
    string? AppSchemeUrl);
