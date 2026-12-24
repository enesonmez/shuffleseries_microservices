using ShuffleSeries.Shared.Core.Exceptions;

namespace ShuffleSeries.UserLibrary.Domain.Exceptions;

public sealed class LibraryMediaNotFoundException(Guid mediaId)
    : NotFoundException($"No movie, series or standalone episode with identifier '{mediaId}' exists.", "LIBRARY_MEDIA_NOT_FOUND");
