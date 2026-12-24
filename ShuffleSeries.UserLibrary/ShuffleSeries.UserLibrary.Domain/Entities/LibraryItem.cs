using ShuffleSeries.Shared.Core.Domain.Primitives;
using ShuffleSeries.UserLibrary.Domain.Enums;

namespace ShuffleSeries.UserLibrary.Domain.Entities;

/// <summary>
/// A title in a user's library. There is one row per user and title, so a title is never in both lists at once.
/// </summary>
public sealed class LibraryItem : AggregateRoot
{
    /// <summary>"Shuffle from my list" needs this many titles in the watchlist (PRD 5.4).</summary>
    public const int MinimumForShuffle = 3;

    private LibraryItem()
    {
    }

    private LibraryItem(Guid userId, Guid mediaId, LibraryStatus status, Guid? moodId, DateTime listedAtUtc)
        : base(Guid.NewGuid())
    {
        UserId = userId;
        MediaId = mediaId;
        Status = status;
        MoodId = moodId;
        ListedAtUtc = listedAtUtc;
    }

    public Guid UserId { get; private set; }

    /// <summary>A movie, a series or a standalone episode.</summary>
    public Guid MediaId { get; private set; }

    public LibraryStatus Status { get; private set; }

    /// <summary>The mood the user was browsing when they added the title.</summary>
    public Guid? MoodId { get; private set; }

    /// <summary>When the title entered the list it is in now. Lists are sorted by this.</summary>
    public DateTime ListedAtUtc { get; private set; }

    public static LibraryItem Create(Guid userId, Guid mediaId, LibraryStatus status, Guid? moodId, DateTime nowUtc)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("UserId cannot be empty.", nameof(userId));

        if (mediaId == Guid.Empty)
            throw new ArgumentException("MediaId cannot be empty.", nameof(mediaId));

        return new LibraryItem(userId, mediaId, status, moodId, nowUtc);
    }

    public void MoveTo(LibraryStatus status, DateTime nowUtc)
    {
        // A repeated request must not push the title back to the top of its list
        if (Status == status)
            return;

        Status = status;
        ListedAtUtc = nowUtc;
    }
}
