using System.Net;

namespace ShuffleSeries.Shared.Core.Exceptions;

public class TooManyRequestsException : CustomException
{
    public TooManyRequestsException(string message = "Too many requests. Please try again later.",
        string? code = "TOO_MANY_REQUESTS")
        : base(message, HttpStatusCode.TooManyRequests, code, "Too Many Requests")
    {
    }
}
