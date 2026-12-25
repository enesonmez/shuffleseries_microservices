using ShuffleSeries.Shared.Core.Domain.Primitives;

namespace ShuffleSeries.Identity.Domain.Entities;

public class RefreshToken : BaseEntity
{
    public Guid UserId { get; private set; }
    public User User { get; private set; } = null!;

    public string TokenHash { get; private set; } = string.Empty;
    public string SecurityStamp { get; private set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; private set; }
    public DateTime? RevokedAtUtc { get; private set; }
    public string? ReplacedByTokenHash { get; private set; }
    public string? CreatedByIp { get; private set; }

    public bool IsExpiredAt(DateTime utcNow) => utcNow >= ExpiresAtUtc;
    public bool IsExpired => IsExpiredAt(DateTime.UtcNow);
    public bool IsRevoked => RevokedAtUtc.HasValue;
    public bool IsActive => !IsRevoked && !IsExpired;
    public bool IsActiveAt(DateTime utcNow) => !IsRevoked && !IsExpiredAt(utcNow);

    private RefreshToken() { }

    internal RefreshToken(Guid userId, string tokenHash, string securityStamp, DateTime expiresAtUtc, string? createdByIp = null) : base(Guid.Empty)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tokenHash);

        UserId = userId;
        TokenHash = tokenHash;
        SecurityStamp = securityStamp;
        ExpiresAtUtc = expiresAtUtc;
        CreatedByIp = createdByIp;
    }

    public void Revoke(string? replacedByTokenHash = null, DateTime? revokedAtUtc = null)
    {
        // The first revocation wins: overwriting it would erase the link to the successor, which is the evidence of a theft.
        if (IsRevoked)
        {
            return;
        }

        RevokedAtUtc = revokedAtUtc ?? DateTime.UtcNow;
        ReplacedByTokenHash = replacedByTokenHash;
    }

    public void ScrubCreatedByIp() => CreatedByIp = null;
}
