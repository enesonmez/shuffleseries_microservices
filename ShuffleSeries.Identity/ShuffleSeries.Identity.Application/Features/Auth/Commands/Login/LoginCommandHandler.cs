using ShuffleSeries.Identity.Application.Common.Interfaces;
using ShuffleSeries.Identity.Application.Features.Auth.Responses;
using ShuffleSeries.Identity.Domain.Enums;
using ShuffleSeries.Identity.Domain.Exceptions;
using ShuffleSeries.Identity.Domain.Repositories;

namespace ShuffleSeries.Identity.Application.Features.Auth.Commands.Login;

public sealed class LoginCommandHandler
{
    private readonly IUserRepository _userRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IAuthResponseService _authResponseService;
    private readonly ILoginAttemptLimiter _loginAttemptLimiter;

    public LoginCommandHandler(
        IUserRepository userRepository,
        IPasswordHasher passwordHasher,
        IAuthResponseService authResponseService,
        ILoginAttemptLimiter loginAttemptLimiter)
    {
        _loginAttemptLimiter = loginAttemptLimiter;
        _userRepository = userRepository;
        _passwordHasher = passwordHasher;
        _authResponseService = authResponseService;
    }

    public async Task<AuthResponse> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim().ToLowerInvariant();

        // Kullanıcı sorgusundan önce: kilit, hesabın var olup olmadığını sızdırmaz.
        if (await _loginAttemptLimiter.IsLockedAsync(email, cancellationToken))
        {
            throw new LoginAttemptsExceededException();
        }

        var user = await _userRepository.GetByEmailAsync(email, cancellationToken);

        if (user is null || user.PasswordHash is null || user.Status != UserStatus.Active)
        {
            _passwordHasher.VerifyPassword(request.Password, _passwordHasher.DummyPasswordHash);
            await _loginAttemptLimiter.RegisterFailureAsync(email, cancellationToken);
            throw new InvalidCredentialsException();
        }

        if (!_passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
        {
            await _loginAttemptLimiter.RegisterFailureAsync(email, cancellationToken);
            throw new InvalidCredentialsException();
        }

        await _loginAttemptLimiter.ResetAsync(email, cancellationToken);

        if (_passwordHasher.NeedsRehash(user.PasswordHash))
        {
            await _userRepository.UpgradePasswordHashAsync(
                user.Id, user.PasswordHash, _passwordHasher.HashPassword(request.Password), cancellationToken);
        }

        return await _authResponseService.CreateAuthResponseAsync(user, request.IpAddress, cancellationToken);
    }
}
