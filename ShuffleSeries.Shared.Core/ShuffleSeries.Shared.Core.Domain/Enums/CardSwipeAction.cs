namespace ShuffleSeries.Shared.Core.Domain.Enums;

/// <summary>What the user did with a shuffle card (PRD Section 5.3).</summary>
public enum CardSwipeAction
{
    Skipped = 1,
    AddedToWatchlist = 2,
    Watched = 3
}
