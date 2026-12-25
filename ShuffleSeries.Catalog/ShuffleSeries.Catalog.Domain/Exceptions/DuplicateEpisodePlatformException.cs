using ShuffleSeries.Shared.Core.Exceptions;

namespace ShuffleSeries.Catalog.Domain.Exceptions;

public sealed class DuplicateEpisodePlatformException : ConflictException
{
    public DuplicateEpisodePlatformException(Guid episodeId, Guid platformId, string countryCode)
        : base($"Episode '{episodeId}' is already associated with platform '{platformId}' in '{countryCode}'.", "DUPLICATE_EPISODE_PLATFORM")
    {
    }
}
