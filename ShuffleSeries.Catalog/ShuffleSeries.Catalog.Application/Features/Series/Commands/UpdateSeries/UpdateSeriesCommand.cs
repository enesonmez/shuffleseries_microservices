using ShuffleSeries.Catalog.Domain.Enums;

namespace ShuffleSeries.Catalog.Application.Features.Series.Commands.UpdateSeries;

public sealed record UpdateSeriesCommand(
    Guid Id,
    int TmdbId,
    string ImdbId,
    int ReleaseYear,
    SeriesType SeriesType,
    int TotalSeasons,
    double? Rating = null,
    int? VoteCount = null,
    string? PosterUrl = null,
    string? BackdropUrl = null);
