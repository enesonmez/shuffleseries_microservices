using ShuffleSeries.Identity.Application.Common.Interfaces;
using ShuffleSeries.Identity.Application.Features.Auth.Responses;
using ShuffleSeries.Identity.Domain.Exceptions;
using ShuffleSeries.Identity.Domain.Repositories;

namespace ShuffleSeries.Identity.Application.Features.Auth.Commands.ConvertGuest;

public sealed class ConvertGuestCommandHandler
{
    private readonly IUserRepository _userRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IGuestConversionService _guestConversionService;
    private readonly TimeProvider _timeProvider;

    public ConvertGuestCommandHandler(
        IUserRepository userRepository,
        IPasswordHasher passwordHasher,
        IGuestConversionService guestConversionService,
        TimeProvider timeProvider)
    {
        _userRepository = userRepository;
        _passwordHasher = passwordHasher;
        _guestConversionService = guestConversionService;
        _timeProvider = timeProvider;
    }

    public async Task<AuthResponse> Handle(ConvertGuestCommand request, CancellationToken cancellationToken)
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

        var email = request.Email.Trim().ToLowerInvariant();
        if (await _userRepository.ExistsByEmailAsync(email, cancellationToken))
        {
            throw new EmailAlreadyInUseException(request.Email);
        }

        var passwordHash = _passwordHasher.HashPassword(request.Password);
        user.ConvertFromGuest(email, passwordHash, _timeProvider.GetUtcNow().UtcDateTime);

        return await _guestConversionService.CompleteConversionAsync(user, request.IpAddress, cancellationToken);
    }
}
