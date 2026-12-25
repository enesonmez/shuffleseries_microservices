using ShuffleSeries.Shared.Core.Exceptions;

namespace ShuffleSeries.Catalog.Domain.Exceptions;

public sealed class DuplicateMediaPlatformException : ConflictException
{
    public DuplicateMediaPlatformException(Guid mediaId, Guid platformId, string countryCode)
        : base($"Media '{mediaId}' is already associated with platform '{platformId}' in '{countryCode}'.", "DUPLICATE_MEDIA_PLATFORM")
    {
    }
}
