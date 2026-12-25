using Microsoft.Extensions.Logging;
using ShuffleSeries.Identity.Application.Common.Interfaces;
using ShuffleSeries.Identity.Application.Features.Auth.Responses;
using ShuffleSeries.Identity.Domain.Enums;
using ShuffleSeries.Identity.Domain.Exceptions;
using ShuffleSeries.Identity.Domain.Repositories;
using ShuffleSeries.Shared.Core.Application.Security;
using ShuffleSeries.Shared.Core.Domain.Repositories;

namespace ShuffleSeries.Identity.Application.Features.Auth.Commands.RefreshToken;

public sealed class RefreshTokenCommandHandler
{
    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ITokenService _tokenService;
    private readonly IPermissionResolver _permissionResolver;
    private readonly TimeProvider _timeProvider;
    private readonly ITokenBlacklistService _blacklistService;
    private readonly ILogger<RefreshTokenCommandHandler> _logger;

    public RefreshTokenCommandHandler(
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        ITokenService tokenService,
        IPermissionResolver permissionResolver,
        TimeProvider timeProvider,
        ITokenBlacklistService blacklistService,
        ILogger<RefreshTokenCommandHandler> logger)
    {
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
        _tokenService = tokenService;
        _permissionResolver = permissionResolver;
        _timeProvider = timeProvider;
        _blacklistService = blacklistService;
        _logger = logger;
    }

    public async Task<TokenResponse> Handle(RefreshTokenCommand request, CancellationToken cancellationToken)
    {
        var incomingHash = _tokenService.HashToken(request.RefreshToken);
        var user = await _userRepository.GetByRefreshTokenHashAsync(incomingHash, cancellationToken);

        if (user is null || (user.Status != UserStatus.Active && user.Status != UserStatus.Guest))
        {
            throw new InvalidRefreshTokenException();
        }

        var currentToken = user.RefreshTokens.FirstOrDefault(rt => rt.TokenHash == incomingHash);
        if (currentToken is null)
        {
            throw new InvalidRefreshTokenException();
        }

        // A stale stamp means a bulk revocation ended every token of this family, even one inserted by a login that was in flight.
        // Without a successor the session was ended on purpose. Either way no thief can hold a live descendant: a forgotten device, not theft.
        if (currentToken.SecurityStamp != user.SecurityStamp
            || currentToken is { IsRevoked: true, ReplacedByTokenHash: null })
        {
            throw new InvalidRefreshTokenException();
        }

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var newRawRefreshToken = _tokenService.DeriveSuccessorRefreshToken(request.RefreshToken);
        var newHashedRefreshToken = _tokenService.HashToken(newRawRefreshToken);

        if (!currentToken.IsRevoked)
        {
            if (currentToken.IsExpiredAt(now))
            {
                throw new RefreshTokenExpiredException();
            }

            // Token Rotation
            var tokenLifetime = user.IsGuest
                ? _tokenService.GuestRefreshTokenLifetime
                : _tokenService.RefreshTokenLifetime;
            currentToken.Revoke(newHashedRefreshToken, revokedAtUtc: now);
            user.AddRefreshToken(newHashedRefreshToken, now.Add(tokenLifetime), request.IpAddress);

            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
        else if (user.IsLostRotationRetry(currentToken, newHashedRefreshToken, now, _tokenService.RefreshTokenReuseGracePeriod))
        {
            // Nothing is written: the client gets the same successor token again.
            if (_logger.IsEnabled(LogLevel.Warning))
            {
                _logger.LogWarning("Rotated refresh token replayed within the grace period for user {UserId}; returning the same successor.", user.Id);
            }
        }
        else
        {
            // OWASP API4: Refresh Token Reuse Detection
            user.RevokeAllRefreshTokens(revokedAtUtc: now);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            var ttl = _tokenService.AccessTokenLifetime;
            await _blacklistService.BlacklistUserTokensAsync(user.Id, ttl, cancellationToken);

            throw new TokenCompromisedException();
        }

        var (roles, permissions) = await _permissionResolver.ResolveEffectivePermissionsAsync(user, cancellationToken);
        var tokenResponse = await _tokenService.GenerateTokensAsync(user, roles, permissions, cancellationToken);

        return new TokenResponse(
            tokenResponse.AccessToken,
            newRawRefreshToken,
            tokenResponse.ExpiresIn
        );
    }
}
