namespace ShuffleSeries.UserLibrary.Domain.Models;

public sealed record MediaEpisodeDetails(
    IReadOnlyDictionary<string, string> SeriesTitles,
    int SeasonNumber,
    int EpisodeNumber);
