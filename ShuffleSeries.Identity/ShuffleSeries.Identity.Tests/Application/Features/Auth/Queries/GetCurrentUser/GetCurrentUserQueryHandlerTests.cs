using Moq;
using ShuffleSeries.Identity.Application.Common.Interfaces;
using ShuffleSeries.Identity.Application.Features.Auth.Queries.GetCurrentUser;
using ShuffleSeries.Identity.Domain.Entities;
using ShuffleSeries.Identity.Domain.Exceptions;
using ShuffleSeries.Identity.Domain.Repositories;

namespace ShuffleSeries.Identity.Tests.Application.Features.Auth.Queries.GetCurrentUser;

public class GetCurrentUserQueryHandlerTests
{
    private readonly Mock<IUserRepository> _userRepositoryMock = new();
    private readonly Mock<IPermissionResolver> _permissionResolverMock = new();
    private readonly GetCurrentUserQueryHandler _handler;

    public GetCurrentUserQueryHandlerTests()
    {
        _handler = new GetCurrentUserQueryHandler(
            _userRepositoryMock.Object,
            _permissionResolverMock.Object);
    }

    [Fact]
    public async Task Handle_WhenUserNotFound_ShouldThrowUserNotFoundException()
    {
        // Arrange
        var userId = Guid.NewGuid();
        _userRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);

        var query = new GetCurrentUserQuery(userId);

        // Act
        var act = async () => await _handler.Handle(query, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<UserNotFoundException>();
    }

    [Fact]
    public async Task Handle_WhenUserExists_ShouldReturnCurrentUserResponse()
    {
        // Arrange
        var user = User.CreateStandard("user@test.com", "hash");
        _userRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync(user.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        _permissionResolverMock.Setup(p => p.ResolveEffectivePermissionsAsync(user, It.IsAny<CancellationToken>()))
            .ReturnsAsync(([SystemRoles.Standard], [SystemPermissions.Catalog.MoviesRead]));

        var query = new GetCurrentUserQuery(user.Id);

        // Act
        var response = await _handler.Handle(query, CancellationToken.None);

        // Assert
        response.Should().NotBeNull();
        response.UserId.Should().Be(user.Id);
        response.Email.Should().Be("user@test.com");
        response.Roles.Should().Contain(SystemRoles.Standard);
        response.Permissions.Should().Contain(SystemPermissions.Catalog.MoviesRead);
        response.IsGuest.Should().BeFalse();
        response.Status.Should().Be("Active");
        response.SignInMethods.Should().Equal("Password");
    }

    [Fact]
    public async Task Handle_WhenUserHasPasswordAndTwoGoogleAccounts_ShouldNameEachMethodOnce()
    {
        // Arrange
        var user = User.CreateSocial("user@test.com", "Google", "google-sub-1", DateTime.UtcNow);
        user.AddLogin("Google", "google-sub-2", "user@test.com", DateTime.UtcNow);
        user.UpdatePassword("hash", DateTime.UtcNow);
        _userRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync(user.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        _permissionResolverMock.Setup(p => p.ResolveEffectivePermissionsAsync(user, It.IsAny<CancellationToken>()))
            .ReturnsAsync(([], []));

        // Act
        var response = await _handler.Handle(new GetCurrentUserQuery(user.Id), CancellationToken.None);

        // Assert
        response.SignInMethods.Should().Equal("Password", "Google");
    }
}
