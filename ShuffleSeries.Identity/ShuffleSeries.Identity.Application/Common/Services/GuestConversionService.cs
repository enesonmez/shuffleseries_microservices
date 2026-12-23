using ShuffleSeries.Identity.Application.Common.Interfaces;
using ShuffleSeries.Identity.Application.Features.Auth.Responses;
using ShuffleSeries.Identity.Domain.Entities;
using ShuffleSeries.Identity.Domain.Repositories;
using ShuffleSeries.Shared.Core.Application.Security;
using ShuffleSeries.Shared.Core.Domain.Constants;

namespace ShuffleSeries.Identity.Application.Common.Services;

internal sealed class GuestConversionService : IGuestConversionService
{
    private readonly IRoleRepository _roleRepository;
    private readonly IAuthResponseService _authResponseService;
    private readonly ITokenService _tokenService;
    private readonly TimeProvider _timeProvider;
    private readonly ITokenBlacklistService _blacklistService;

    public GuestConversionService(
        IRoleRepository roleRepository,
        IAuthResponseService authResponseService,
        ITokenService tokenService,
        TimeProvider timeProvider,
        ITokenBlacklistService blacklistService)
    {
        _roleRepository = roleRepository;
        _authResponseService = authResponseService;
        _tokenService = tokenService;
        _timeProvider = timeProvider;
        _blacklistService = blacklistService;
    }

    public async Task<AuthResponse> CompleteConversionAsync(
        User user,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        // Transition from Guest role to Standard role
        var guestRole = await _roleRepository.GetByNameAsync(SystemRoles.Guest, cancellationToken);
        if (guestRole is not null)
        {
            user.RemoveRole(guestRole.Id);
        }

        var standardRole = await _roleRepository.GetDefaultRoleAsync(cancellationToken)
                          ?? await _roleRepository.GetByNameAsync(SystemRoles.Standard, cancellationToken);
        if (standardRole is not null)
        {
            user.AssignRole(standardRole.Id);
        }

        // Every access token issued while the user was a guest dies here, not only the caller's: an earlier
        // holder of the guest session must not reach the permanent account. The cut-off precedes the new token.
        var guestTokensCutoff = _timeProvider.GetUtcNow().AddMilliseconds(-1);
        var authResponse = await _authResponseService.CreateAuthResponseAsync(user, ipAddress, cancellationToken);
        await _blacklistService.BlacklistUserTokensAsync(
            user.Id,
            _tokenService.AccessTokenLifetime,
            guestTokensCutoff,
            cancellationToken);

        return authResponse;
    }
}
