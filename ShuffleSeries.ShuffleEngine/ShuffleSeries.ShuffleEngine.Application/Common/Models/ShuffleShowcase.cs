using ShuffleSeries.ShuffleEngine.Domain.Models;

namespace ShuffleSeries.ShuffleEngine.Application.Common.Models;

/// <summary>What one pod remembers about a pool, enough to deal cards without Redis.</summary>
/// <param name="Titles">Every title of the last load. Finds the source of "similar" and "this series" requests.</param>
/// <param name="Featured">The best titles, the only ones whose card content is kept.</param>
/// <param name="Media">Card content of the featured movies and series.</param>
/// <param name="Episodes">Card content of the featured episodes.</param>
public sealed record ShuffleShowcase(
    IReadOnlyList<ShuffleCandidate> Titles,
    IReadOnlyList<ShuffleCandidate> Featured,
    IReadOnlyDictionary<Guid, ShuffleMediaSnapshot> Media,
    IReadOnlyDictionary<Guid, ShuffleEpisodeSnapshot> Episodes);
