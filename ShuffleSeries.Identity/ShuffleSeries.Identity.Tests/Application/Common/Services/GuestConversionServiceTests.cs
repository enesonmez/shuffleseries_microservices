using Moq;
using ShuffleSeries.Identity.Application.Common.Interfaces;
using ShuffleSeries.Identity.Application.Common.Services;
using ShuffleSeries.Identity.Domain.Entities;
using ShuffleSeries.Identity.Domain.Repositories;
using ShuffleSeries.Shared.Core.Application.Security;

namespace ShuffleSeries.Identity.Tests.Application.Common.Services;

public class GuestConversionServiceTests
{
    private readonly Mock<IRoleRepository> _roleRepositoryMock = new();
    private readonly Mock<IAuthResponseService> _authResponseServiceMock = new();
    private readonly Mock<ITokenService> _tokenServiceMock = new();
    private readonly Mock<ITokenBlacklistService> _blacklistServiceMock = new();
    private readonly GuestConversionService _service;

    public GuestConversionServiceTests()
    {
        _tokenServiceMock.Setup(t => t.AccessTokenLifetime).Returns(TimeSpan.FromHours(1));
        _service = new GuestConversionService(
            _roleRepositoryMock.Object,
            _authResponseServiceMock.Object,
            _tokenServiceMock.Object,
            TimeProvider.System,
            _blacklistServiceMock.Object);
    }

    [Fact]
    public async Task CompleteConversionAsync_ShouldSwapRoles_AndRevokeAllTokensIssuedBeforeTheNewOne()
    {
        // Arrange
        var user = User.CreateGuest();
        var guestRole = Role.Create(SystemRoles.Guest, "Guest");
        var standardRole = Role.Create(SystemRoles.Standard, "Standard");
        user.AssignRole(guestRole.Id);
        _roleRepositoryMock.Setup(r => r.GetByNameAsync(SystemRoles.Guest, It.IsAny<CancellationToken>())).ReturnsAsync(guestRole);
        _roleRepositoryMock.Setup(r => r.GetDefaultRoleAsync(It.IsAny<CancellationToken>())).ReturnsAsync(standardRole);

        var expected = new AuthResponse(user.Id, user.Email, false, [SystemRoles.Standard], [], "jwt", "refresh", 3600);
        var newTokenIssuedAt = DateTimeOffset.MinValue;
        _authResponseServiceMock.Setup(a => a.CreateAuthResponseAsync(user, "127.0.0.1", It.IsAny<CancellationToken>()))
            .Callback(() => newTokenIssuedAt = DateTimeOffset.UtcNow)
            .ReturnsAsync(expected);

        // Act
        var response = await _service.CompleteConversionAsync(user, "127.0.0.1", CancellationToken.None);

        // Assert
        response.Should().BeSameAs(expected);
        user.UserRoles.Should().ContainSingle(ur => ur.RoleId == standardRole.Id);
        _blacklistServiceMock.Verify(b => b.BlacklistUserTokensAsync(
            user.Id,
            TimeSpan.FromHours(1),
            It.Is<DateTimeOffset?>(cutoff => cutoff < newTokenIssuedAt),
            It.IsAny<CancellationToken>()), Times.Once);
    }
}
