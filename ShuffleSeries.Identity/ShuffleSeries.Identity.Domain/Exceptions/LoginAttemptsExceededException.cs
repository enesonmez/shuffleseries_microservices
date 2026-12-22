using ShuffleSeries.Shared.Core.Exceptions;

namespace ShuffleSeries.Identity.Domain.Exceptions;

public sealed class LoginAttemptsExceededException : TooManyRequestsException
{
    private const string DefaultCode = "LOGIN_ATTEMPTS_EXCEEDED";

    public LoginAttemptsExceededException(string message = "Too many failed login attempts. Please try again later.")
        : base(message, DefaultCode)
    {
    }
}
