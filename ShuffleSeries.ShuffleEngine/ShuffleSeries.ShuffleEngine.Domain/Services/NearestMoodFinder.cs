using ShuffleSeries.ShuffleEngine.Domain.Models;

namespace ShuffleSeries.ShuffleEngine.Domain.Services;

/// <summary>
/// Suggests where to go when a mood runs out of cards: the mood that appears together with it most often in the catalog
/// (Jaccard) and still has cards for this user.
/// </summary>
public static class NearestMoodFinder
{
    public static MoodSuggestion? Find(
        IReadOnlyList<ShuffleCandidate> candidates,
        Guid moodId,
        ShuffleFilter filter)
    {
        var anyMood = filter with { MoodId = null };
        var moods = new Dictionary<Guid, (int Total, int Shared, int Available)>();
        var requestedTotal = 0;

        foreach (var candidate in candidates)
        {
            var hasRequestedMood = candidate.MoodIds.Contains(moodId);
            var isAvailable = anyMood.Matches(candidate);
            requestedTotal += hasRequestedMood ? 1 : 0;

            foreach (var id in candidate.MoodIds)
            {
                var (total, shared, available) = moods.GetValueOrDefault(id);
                moods[id] = (total + 1, shared + (hasRequestedMood ? 1 : 0), available + (isAvailable ? 1 : 0));
            }
        }

        return moods
            .Where(m => m.Key != moodId && m.Value.Available > 0)
            .OrderByDescending(m => (double)m.Value.Shared / (m.Value.Total + requestedTotal - m.Value.Shared))
            .ThenByDescending(m => m.Value.Available)
            .Select(m => new MoodSuggestion(m.Key, m.Value.Available))
            .FirstOrDefault();
    }
}
