using System.Net;
using ShuffleSeries.Shared.Core.Exceptions;

namespace ShuffleSeries.ShuffleEngine.Domain.Exceptions;

public sealed class TicketsUnavailableException(Exception innerException)
    : CustomException(
        "The ticket could not be taken. Repeat the request with the same idempotency key.",
        HttpStatusCode.ServiceUnavailable,
        "TICKETS_UNAVAILABLE",
        innerException: innerException);
