using ShuffleSeries.Identity.Application.Features.Auth.Responses;
using ShuffleSeries.Identity.Domain.Entities;

namespace ShuffleSeries.Identity.Application.Common.Interfaces;

public interface ITokenService
{
    TimeSpan AccessTokenLifetime { get; }
    TimeSpan RefreshTokenLifetime { get; }
    TimeSpan GuestRefreshTokenLifetime { get; }

    /// <summary>How long a just-rotated refresh token may be replayed by a client that lost the response. Zero disables it.</summary>
    TimeSpan RefreshTokenReuseGracePeriod { get; }

    Task<TokenResponse> GenerateTokensAsync(User user, IReadOnlyList<string> roles, IReadOnlyList<string> permissions, CancellationToken cancellationToken = default);
    string HashToken(string token);
    string GenerateRefreshToken();

    /// <summary>
    /// Derives the token that replaces <paramref name="refreshToken"/>. The same input always yields the same successor,
    /// so a lost response can be repeated without storing the raw token anywhere.
    /// </summary>
    string DeriveSuccessorRefreshToken(string refreshToken);

    (string? JwtId, DateTime? ExpiresAtUtc) ExtractTokenInfo(string token, Guid? expectedUserId = null);
}
