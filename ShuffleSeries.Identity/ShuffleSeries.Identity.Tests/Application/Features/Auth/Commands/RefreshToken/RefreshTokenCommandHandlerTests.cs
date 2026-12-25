using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using ShuffleSeries.Identity.Application.Common.Interfaces;
using ShuffleSeries.Identity.Application.Features.Auth.Commands.RefreshToken;
using ShuffleSeries.Identity.Domain.Entities;
using ShuffleSeries.Identity.Domain.Exceptions;
using ShuffleSeries.Identity.Domain.Repositories;
using ShuffleSeries.Shared.Core.Domain.Repositories;

namespace ShuffleSeries.Identity.Tests.Application.Features.Auth.Commands.RefreshToken;

public class RefreshTokenCommandHandlerTests
{
    private const string OldRaw = "old_raw";
    private const string OldHash = "old_hash";
    private const string SuccessorRaw = "successor_raw";
    private const string SuccessorHash = "successor_hash";

    private readonly Mock<IUserRepository> _userRepositoryMock = new();
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();
    private readonly Mock<ITokenService> _tokenServiceMock = new();
    private readonly Mock<IPermissionResolver> _permissionResolverMock = new();
    private readonly Mock<ShuffleSeries.Shared.Core.Application.Security.ITokenBlacklistService> _blacklistServiceMock = new();
    private readonly User _user = User.CreateGuest();
    private readonly RefreshTokenCommandHandler _handler;

    public RefreshTokenCommandHandlerTests()
    {
        _tokenServiceMock.Setup(t => t.AccessTokenLifetime).Returns(TimeSpan.FromHours(1));
        _tokenServiceMock.Setup(t => t.GuestRefreshTokenLifetime).Returns(TimeSpan.FromDays(30));
        _tokenServiceMock.Setup(t => t.RefreshTokenReuseGracePeriod).Returns(TimeSpan.FromSeconds(30));
        _tokenServiceMock.Setup(t => t.HashToken(OldRaw)).Returns(OldHash);
        _tokenServiceMock.Setup(t => t.DeriveSuccessorRefreshToken(OldRaw)).Returns(SuccessorRaw);
        _tokenServiceMock.Setup(t => t.HashToken(SuccessorRaw)).Returns(SuccessorHash);
        _tokenServiceMock.Setup(t => t.GenerateTokensAsync(It.IsAny<User>(), It.IsAny<IReadOnlyList<string>>(), It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TokenResponse("new_access_jwt", string.Empty, 3600));
        _userRepositoryMock.Setup(r => r.GetByRefreshTokenHashAsync(OldHash, It.IsAny<CancellationToken>())).ReturnsAsync(_user);

        _handler = new RefreshTokenCommandHandler(
            _userRepositoryMock.Object,
            _unitOfWorkMock.Object,
            _tokenServiceMock.Object,
            _permissionResolverMock.Object,
            TimeProvider.System,
            _blacklistServiceMock.Object,
            NullLogger<RefreshTokenCommandHandler>.Instance);
    }

    [Fact]
    public async Task Handle_WhenTokenIsValid_ShouldRotateToken_AndReturnNewTokens()
    {
        var oldToken = _user.AddRefreshToken(OldHash, DateTime.UtcNow.AddDays(7));

        var result = await Refresh();

        result.AccessToken.Should().Be("new_access_jwt");
        result.RefreshToken.Should().Be(SuccessorRaw);
        oldToken.ReplacedByTokenHash.Should().Be(SuccessorHash);
        _user.RefreshTokens.Should().ContainSingle(rt => rt.TokenHash == SuccessorHash && !rt.IsRevoked);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenRotatedTokenIsReplayedWithinGrace_ShouldReturnSameSuccessor_WithoutWriting()
    {
        GivenRotatedToken(TimeSpan.FromSeconds(10));
        var oldToken = _user.RefreshTokens.Single(rt => rt.TokenHash == OldHash);
        var rotatedAt = oldToken.RevokedAtUtc;

        var first = await Refresh();
        var second = await Refresh();

        first.RefreshToken.Should().Be(SuccessorRaw);
        second.RefreshToken.Should().Be(SuccessorRaw);
        oldToken.RevokedAtUtc.Should().Be(rotatedAt, because: "the window must not slide with each replay");
        _user.RefreshTokens.Should().HaveCount(2);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _blacklistServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Handle_WhenRotatedTokenIsReplayedAfterGrace_ShouldRevokeAllSessions()
    {
        GivenRotatedToken(TimeSpan.FromSeconds(31));

        await ThenReplayIsTreatedAsTheft();
    }

    [Fact]
    public async Task Handle_WhenSuccessorWasAlreadyUsed_ShouldRevokeAllSessions_EvenWithinGrace()
    {
        GivenRotatedToken(TimeSpan.FromSeconds(5));
        _user.RevokeRefreshToken(SuccessorHash, "third_hash", DateTime.UtcNow);
        _user.AddRefreshToken("third_hash", DateTime.UtcNow.AddDays(30));

        await ThenReplayIsTreatedAsTheft();
    }

    [Fact]
    public async Task Handle_WhenTokenWasRevokedByLogout_ShouldRejectOnlyPresentedToken()
    {
        _user.AddRefreshToken(OldHash, DateTime.UtcNow.AddDays(7)).Revoke();
        var otherDevice = _user.AddRefreshToken("other_device", DateTime.UtcNow.AddDays(7));

        await ThenOnlyPresentedTokenIsRejected(otherDevice);
    }

    [Fact]
    public async Task Handle_WhenStoredSuccessorDoesNotMatchDerivedOne_ShouldRevokeAllSessions()
    {
        // The signing secret changed between the two requests: the derived token would not exist in the database.
        _user.AddRefreshToken(OldHash, DateTime.UtcNow.AddDays(7)).Revoke("hash_from_old_secret", DateTime.UtcNow);
        _user.AddRefreshToken("hash_from_old_secret", DateTime.UtcNow.AddDays(30));

        await ThenReplayIsTreatedAsTheft();
    }

    [Fact]
    public async Task Handle_WhenGraceIsDisabled_ShouldRevokeAllSessions()
    {
        _tokenServiceMock.Setup(t => t.RefreshTokenReuseGracePeriod).Returns(TimeSpan.Zero);
        GivenRotatedToken(TimeSpan.Zero);

        await ThenReplayIsTreatedAsTheft();
    }

    [Fact]
    public async Task Handle_WhenTokenIsExpired_ShouldThrowRefreshTokenExpiredException()
    {
        _user.AddRefreshToken(OldHash, DateTime.UtcNow.AddSeconds(-1));

        Func<Task> act = Refresh;

        await act.Should().ThrowAsync<RefreshTokenExpiredException>();
    }

    [Fact]
    public async Task Handle_WhenSecurityStampChangedAfterIssue_ShouldRejectOnlyPresentedToken()
    {
        _user.AddRefreshToken(OldHash, DateTime.UtcNow.AddDays(7));
        _user.TouchSecurityStamp();
        var currentSession = _user.AddRefreshToken("current_session", DateTime.UtcNow.AddDays(7));

        await ThenOnlyPresentedTokenIsRejected(currentSession);
    }

    [Fact]
    public async Task Handle_WhenRotatedTokenIsOlderThanBulkRevocation_ShouldRejectOnlyPresentedToken()
    {
        GivenRotatedToken(TimeSpan.FromSeconds(31));
        _user.RevokeAllRefreshTokens(DateTime.UtcNow);
        var newSession = _user.AddRefreshToken("new_session", DateTime.UtcNow.AddDays(7));

        await ThenOnlyPresentedTokenIsRejected(newSession);
    }

    [Fact]
    public async Task Handle_WhenSuccessorHasStaleSecurityStamp_ShouldNotReturnIt_EvenWithinGrace()
    {
        GivenRotatedToken(TimeSpan.FromSeconds(5));
        _user.TouchSecurityStamp();
        var currentSession = _user.AddRefreshToken("current_session", DateTime.UtcNow.AddDays(7));

        await ThenOnlyPresentedTokenIsRejected(currentSession);
    }

    private void GivenRotatedToken(TimeSpan rotatedAgo)
    {
        _user.AddRefreshToken(OldHash, DateTime.UtcNow.AddDays(7)).Revoke(SuccessorHash, DateTime.UtcNow - rotatedAgo);
        _user.AddRefreshToken(SuccessorHash, DateTime.UtcNow.AddDays(30));
    }

    private Task<TokenResponse> Refresh() => _handler.Handle(new RefreshTokenCommand(OldRaw), CancellationToken.None);

    private async Task ThenOnlyPresentedTokenIsRejected(ShuffleSeries.Identity.Domain.Entities.RefreshToken otherSession)
    {
        Func<Task> act = Refresh;

        await act.Should().ThrowAsync<InvalidRefreshTokenException>();
        otherSession.IsRevoked.Should().BeFalse();
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        _blacklistServiceMock.VerifyNoOtherCalls();
    }

    private async Task ThenReplayIsTreatedAsTheft()
    {
        Func<Task> act = Refresh;
        var ex = await act.Should().ThrowAsync<TokenCompromisedException>();

        ex.Which.Code.Should().Be("TOKEN_REUSE_DETECTED");
        _user.RefreshTokens.Should().AllSatisfy(rt => rt.IsRevoked.Should().BeTrue());
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _blacklistServiceMock.Verify(b => b.BlacklistUserTokensAsync(_user.Id, TimeSpan.FromHours(1), It.IsAny<CancellationToken>()), Times.Once);
    }
}
