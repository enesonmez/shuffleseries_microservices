using ShuffleSeries.Identity.Application.Common.Interfaces;
using ShuffleSeries.Identity.Application.Features.Auth.Responses;
using ShuffleSeries.Identity.Domain.Exceptions;
using ShuffleSeries.Identity.Domain.Repositories;

namespace ShuffleSeries.Identity.Application.Features.Auth.Commands.ConvertGuestSocial;

public sealed class ConvertGuestSocialCommandHandler
{
    private readonly IUserRepository _userRepository;
    private readonly IExternalAuthService _externalAuthService;
    private readonly IGuestConversionService _guestConversionService;
    private readonly TimeProvider _timeProvider;

    public ConvertGuestSocialCommandHandler(
        IUserRepository userRepository,
        IExternalAuthService externalAuthService,
        IGuestConversionService guestConversionService,
        TimeProvider timeProvider)
    {
        _userRepository = userRepository;
        _externalAuthService = externalAuthService;
        _guestConversionService = guestConversionService;
        _timeProvider = timeProvider;
    }

    public async Task<AuthResponse> Handle(ConvertGuestSocialCommand request, CancellationToken cancellationToken)
    {
        var user = await _userRepository.GetByIdAsync(request.UserId, cancellationToken);
        if (user is null)
        {
            throw new UserNotFoundException("Guest user account not found.");
        }

        if (!user.IsGuest)
        {
            throw new UserAlreadyRegisteredException();
        }

        var externalPrincipal = await _externalAuthService.VerifyTokenAsync(request.Provider, request.IdToken, cancellationToken);
        if (externalPrincipal is null)
        {
            throw new InvalidExternalTokenException(request.Provider);
        }

        // Accounts are never merged: on conflict the guest session stays intact and the client offers a normal social login.
        if (await _userRepository.GetByLoginAsync(externalPrincipal.Provider, externalPrincipal.SubjectId, cancellationToken) is not null)
        {
            throw new SocialAccountAlreadyLinkedException(externalPrincipal.Provider);
        }

        var email = externalPrincipal.EmailOrPlaceholder;
        if (await _userRepository.ExistsByEmailAsync(email, cancellationToken))
        {
            throw new EmailAlreadyInUseException(email);
        }

        user.ConvertFromGuestWithSocial(
            email,
            externalPrincipal.Provider,
            externalPrincipal.SubjectId,
            _timeProvider.GetUtcNow().UtcDateTime);

        return await _guestConversionService.CompleteConversionAsync(user, request.IpAddress, cancellationToken);
    }
}
