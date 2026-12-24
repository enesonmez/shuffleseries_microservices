using ShuffleSeries.Shared.Core.Exceptions;

namespace ShuffleSeries.ShuffleEngine.Domain.Exceptions;

public sealed class ShuffleItemNotFoundException(Guid itemId)
    : NotFoundException($"No title with identifier '{itemId}' is in the shuffle pool.", "SHUFFLE_ITEM_NOT_FOUND");
