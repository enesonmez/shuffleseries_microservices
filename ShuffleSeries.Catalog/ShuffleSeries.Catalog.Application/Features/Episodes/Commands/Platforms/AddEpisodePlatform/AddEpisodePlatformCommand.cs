namespace ShuffleSeries.Catalog.Application.Features.Episodes.Commands.Platforms.AddEpisodePlatform;

public sealed record AddEpisodePlatformCommand(
    Guid EpisodeId,
    Guid PlatformId,
    string CountryCode,
    string WebUrl,
    string? AppSchemeUrl = null);
