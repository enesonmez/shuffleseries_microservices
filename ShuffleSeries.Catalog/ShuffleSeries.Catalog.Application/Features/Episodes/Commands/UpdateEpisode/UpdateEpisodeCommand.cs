namespace ShuffleSeries.Catalog.Application.Features.Episodes.Commands.UpdateEpisode;

public sealed record UpdateEpisodeCommand(
    Guid Id,
    int EpisodeNumber,
    bool IsStandalone,
    int? RuntimeMinutes = null,
    double? Rating = null,
    string? ThumbnailUrl = null);
