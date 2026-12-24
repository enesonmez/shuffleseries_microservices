using System.Net;
using ShuffleSeries.Shared.Core.Exceptions;

namespace ShuffleSeries.ShuffleEngine.Domain.Exceptions;

public sealed class ShufflePoolNotReadyException()
    : CustomException(
        "The shuffle pool is still being prepared. Please try again shortly.",
        HttpStatusCode.ServiceUnavailable,
        "SHUFFLE_POOL_NOT_READY");
