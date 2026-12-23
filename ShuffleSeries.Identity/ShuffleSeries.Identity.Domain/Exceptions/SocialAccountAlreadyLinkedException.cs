using ShuffleSeries.Shared.Core.Exceptions;

namespace ShuffleSeries.Identity.Domain.Exceptions;

public sealed class SocialAccountAlreadyLinkedException : ConflictException
{
    private const string DefaultCode = "SOCIAL_ACCOUNT_ALREADY_LINKED";

    public SocialAccountAlreadyLinkedException(string provider)
        : base($"This {provider} account is already linked to another user.", DefaultCode)
    {
    }
}
