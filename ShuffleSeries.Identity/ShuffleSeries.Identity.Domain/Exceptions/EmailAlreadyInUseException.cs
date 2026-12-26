using ShuffleSeries.Shared.Core.Exceptions;

namespace ShuffleSeries.Identity.Domain.Exceptions;

public sealed class EmailAlreadyInUseException : ConflictException
{
    private const string DefaultCode = "USER_ALREADY_EXISTS";

    // The message is written to the logs, so it must not carry the address.
    public EmailAlreadyInUseException()
        : base("A user with this email already exists.", DefaultCode)
    {
    }
}
