namespace ShuffleSeries.UserLibrary.Application.Features.Library.Responses;

public sealed record LibraryEpisodeInfoResponse(
    Guid SeriesId,
    string SeriesTitle,
    int SeasonNumber,
    int EpisodeNumber);
