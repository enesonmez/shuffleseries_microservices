namespace ShuffleSeries.Economy.Domain.Entities;

/// <summary>A title the user has rated before. Changing the rating does not count towards a reward again.</summary>
public sealed class RatedMedia(Guid userId, Guid mediaId)
{
    public Guid UserId { get; private set; } = userId;

    public Guid MediaId { get; private set; } = mediaId;
}
