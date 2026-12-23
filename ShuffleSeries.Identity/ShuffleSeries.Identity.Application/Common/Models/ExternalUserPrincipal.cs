namespace ShuffleSeries.Identity.Application.Common.Models;

public sealed record ExternalUserPrincipal(
    string Provider,
    string SubjectId,
    string? Email,
    string? Name
)
{
    // Apple may omit the email; the account still needs a unique, non-deliverable address.
    public string EmailOrPlaceholder => !string.IsNullOrWhiteSpace(Email)
        ? Email.Trim().ToLowerInvariant()
        : $"{Provider.ToLowerInvariant()}_{SubjectId}@shuffleseries.internal";
}
