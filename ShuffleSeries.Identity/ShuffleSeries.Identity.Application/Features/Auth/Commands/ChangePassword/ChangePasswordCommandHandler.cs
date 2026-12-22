using ShuffleSeries.Identity.Application.Common.Interfaces;
using ShuffleSeries.Identity.Domain.Exceptions;
using ShuffleSeries.Identity.Domain.Repositories;
using ShuffleSeries.Shared.Core.Application.Security;
using ShuffleSeries.Shared.Core.Domain.Repositories;

namespace ShuffleSeries.Identity.Application.Features.Auth.Commands.ChangePassword;

public sealed class ChangePasswordCommandHandler
{
    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPasswordHasher _passwordHasher;
    private readonly TimeProvider _timeProvider;
    private readonly ITokenService _tokenService;
    private readonly ITokenBlacklistService _blacklistService;

    public ChangePasswordCommandHandler(
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        IPasswordHasher passwordHasher,
        TimeProvider timeProvider,
        ITokenBlacklistService blacklistService,
        ITokenService tokenService)
    {
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
        _passwordHasher = passwordHasher;
        _timeProvider = timeProvider;
        _blacklistService = blacklistService;
        _tokenService = tokenService;
    }

    public async Task Handle(ChangePasswordCommand request, CancellationToken cancellationToken)
    {
        var user = await _userRepository.GetByIdAsync(request.UserId, cancellationToken);
        if (user is null)
        {
            throw new UserNotFoundException();
        }

        if (user.PasswordHash is null || !_passwordHasher.VerifyPassword(request.CurrentPassword, user.PasswordHash))
        {
            throw new InvalidCurrentPasswordException();
        }

        var newPasswordHash = _passwordHasher.HashPassword(request.NewPassword);
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        user.UpdatePassword(newPasswordHash, revokedAtUtc: now);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var ttl = _tokenService.AccessTokenLifetime;
        await _blacklistService.BlacklistUserTokensAsync(user.Id, ttl, cancellationToken);
    }
}
