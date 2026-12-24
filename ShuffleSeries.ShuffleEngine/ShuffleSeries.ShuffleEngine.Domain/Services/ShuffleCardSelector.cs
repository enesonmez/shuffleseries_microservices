using ShuffleSeries.ShuffleEngine.Domain.Constants;
using ShuffleSeries.ShuffleEngine.Domain.Models;

namespace ShuffleSeries.ShuffleEngine.Domain.Services;

/// <summary>
/// Stages 2 and 3 of PRD Section 6.2: scores the filtered candidates and draws distinct cards by chance.
/// </summary>
public static class ShuffleCardSelector
{
    /// <summary>Largest <c>count</c> accepted by <see cref="Draw"/>; also bounds the stack buffers.</summary>
    public const int MaxDraw = 16;

    /// <summary>
    /// Draws up to <paramref name="count"/> cards in one pass over the candidates, allocating nothing per candidate.
    /// Adding Gumbel noise to a log-weight and keeping the largest keys is a softmax draw without replacement.
    /// </summary>
    public static List<ShuffleCandidate> Draw(
        IReadOnlyList<ShuffleCandidate> candidates,
        ShuffleFilter filter,
        UserFeatureVector tastes,
        int count,
        Random random,
        ShuffleCandidate? similarTo = null,
        bool preferShortEpisodes = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, MaxDraw);

        var mainPool = new TopDraws(stackalloc Slot[count]);
        var hiddenGems = new TopDraws(stackalloc Slot[count]);

        for (var i = 0; i < candidates.Count; i++)
        {
            var candidate = candidates[i];
            if (!filter.Matches(candidate))
            {
                continue;
            }

            var score = candidate.BaseScore;
            if (similarTo is not null)
            {
                var similarity = CalculateSimilarity(similarTo, candidate);
                if (similarity <= 0)
                {
                    continue;
                }

                score *= similarity;
            }

            var chance = tastes.CalculateSuitabilityMultiplier(candidate.MoodIds, candidate.GenreIds, candidate.DirectorKey)
                         / candidate.SeriesPoolSize;
            if (preferShortEpisodes && IsOutsideRouletteLength(candidate.RuntimeMinutes))
            {
                chance *= ShuffleDomainConstants.RouletteOffLengthFactor;
            }

            var gumbelNoise = -Math.Log(-Math.Log(random.NextDouble()));
            var key = (score / ShuffleDomainConstants.SoftmaxTemperature) + Math.Log(chance) + gumbelNoise;

            if (candidate.IsHiddenGem)
            {
                hiddenGems.Offer(key, i);
            }
            else
            {
                mainPool.Offer(key, i);
            }
        }

        return MergeTiers(candidates, mainPool, hiddenGems, count, random);
    }

    /// <summary>
    /// Share of moods, genres and director two titles have in common (Jaccard). 0 when they share no mood or are the same title.
    /// </summary>
    public static double CalculateSimilarity(ShuffleCandidate source, ShuffleCandidate other)
    {
        if (source.Id == other.Id)
        {
            return 0;
        }

        var sharedMoods = CountShared(source.MoodIds, other.MoodIds);
        if (sharedMoods == 0)
        {
            return 0;
        }

        var sharesDirector = source.DirectorKey is not null && source.DirectorKey == other.DirectorKey;
        var shared = sharedMoods + CountShared(source.GenreIds, other.GenreIds) + (sharesDirector ? 1 : 0);

        return (double)shared / (CountFeatures(source) + CountFeatures(other) - shared);
    }

    private static List<ShuffleCandidate> MergeTiers(
        IReadOnlyList<ShuffleCandidate> candidates,
        TopDraws mainPool,
        TopDraws hiddenGems,
        int count,
        Random random)
    {
        var cards = new List<ShuffleCandidate>(count);
        var main = 0;
        var gem = 0;

        while (cards.Count < count && (main < mainPool.Count || gem < hiddenGems.Count))
        {
            var takeGem = gem < hiddenGems.Count &&
                          (main >= mainPool.Count || random.NextDouble() < ShuffleDomainConstants.HiddenGemShare);

            cards.Add(candidates[takeGem ? hiddenGems[gem++] : mainPool[main++]]);
        }

        return cards;
    }

    private static bool IsOutsideRouletteLength(int? runtimeMinutes) =>
        runtimeMinutes is < ShuffleDomainConstants.RouletteMinMinutes or > ShuffleDomainConstants.RouletteMaxMinutes;

    private static int CountFeatures(ShuffleCandidate candidate) =>
        candidate.MoodIds.Length + candidate.GenreIds.Length + (candidate.DirectorKey is null ? 0 : 1);

    private static int CountShared(Guid[] left, Guid[] right)
    {
        var shared = 0;
        foreach (var id in left)
        {
            if (right.Contains(id))
            {
                shared++;
            }
        }

        return shared;
    }

    private readonly record struct Slot(double Key, int Index);

    /// <summary>Keeps the highest keys seen so far, sorted from high to low.</summary>
    private ref struct TopDraws(Span<Slot> slots)
    {
        private readonly Span<Slot> _slots = slots;

        public int Count { get; private set; }

        public readonly int this[int rank] => _slots[rank].Index;

        public void Offer(double key, int index)
        {
            if (Count == _slots.Length && key <= _slots[^1].Key)
            {
                return;
            }

            var slot = Count < _slots.Length ? Count++ : Count - 1;
            for (; slot > 0 && _slots[slot - 1].Key < key; slot--)
            {
                _slots[slot] = _slots[slot - 1];
            }

            _slots[slot] = new Slot(key, index);
        }
    }
}
