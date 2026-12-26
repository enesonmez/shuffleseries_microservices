using Moq;
using ShuffleSeries.Identity.Application.Common.Interfaces;
using ShuffleSeries.Identity.Application.Common.Models;
using ShuffleSeries.Identity.Application.Features.Auth.Commands.ConvertGuestSocial;
using ShuffleSeries.Identity.Domain.Entities;
using ShuffleSeries.Identity.Domain.Exceptions;
using ShuffleSeries.Identity.Domain.Repositories;

namespace ShuffleSeries.Identity.Tests.Application.Features.Auth.Commands.ConvertGuestSocial;

public class ConvertGuestSocialCommandHandlerTests
{
    private readonly Mock<IUserRepository> _userRepositoryMock = new();
    private readonly Mock<IExternalAuthService> _externalAuthServiceMock = new();
    private readonly Mock<IGuestConversionService> _guestConversionServiceMock = new();
    private readonly User _guest = User.CreateGuest();
    private readonly ConvertGuestSocialCommandHandler _handler;

    public ConvertGuestSocialCommandHandlerTests()
    {
        _userRepositoryMock.Setup(r => r.GetByIdAsync(_guest.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_guest);
        _handler = new ConvertGuestSocialCommandHandler(
            _userRepositoryMock.Object,
            _externalAuthServiceMock.Object,
            _guestConversionServiceMock.Object,
            TimeProvider.System);
    }

    [Fact]
    public async Task Handle_WhenValidGuest_ShouldLinkSocialAccountToSameUser_AndCompleteConversion()
    {
        GivenPrincipal(new ExternalUserPrincipal("Google", "sub_1", "Guest@Gmail.com", null));
        var expected = new AuthResponse(_guest.Id, "guest@gmail.com", false, [SystemRoles.Standard], [], "jwt", "refresh", 3600);
        _guestConversionServiceMock.Setup(c => c.CompleteConversionAsync(_guest, "127.0.0.1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        var response = await _handler.Handle(
            new ConvertGuestSocialCommand(_guest.Id, "google", "token", "127.0.0.1"), CancellationToken.None);

        response.Should().BeSameAs(expected);
        _guest.IsGuest.Should().BeFalse();
        _guest.Email.Should().Be("guest@gmail.com");
        _guest.UserLogins.Should().ContainSingle(l => l.Provider == "Google" && l.ProviderKey == "sub_1");
    }

    [Fact]
    public async Task Handle_WhenAppleOmitsEmail_ShouldUsePlaceholderAddress()
    {
        GivenPrincipal(new ExternalUserPrincipal("Apple", "sub_2", null, null));

        await _handler.Handle(Command, CancellationToken.None);

        _guest.Email.Should().Be("apple_sub_2@shuffleseries.internal");
        _userRepositoryMock.Verify(r => r.ExistsByEmailAsync("apple_sub_2@shuffleseries.internal", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_WhenUserNotFound_ShouldThrowUserNotFoundException()
    {
        var act = () => _handler.Handle(Command with { UserId = Guid.NewGuid() }, CancellationToken.None);

        await act.Should().ThrowAsync<UserNotFoundException>();
    }

    [Fact]
    public async Task Handle_WhenUserIsNotGuest_ShouldThrow_WithoutCallingProvider()
    {
        var registered = User.CreateStandard("standard@test.com", "hash");
        _userRepositoryMock.Setup(r => r.GetByIdAsync(registered.Id, It.IsAny<CancellationToken>())).ReturnsAsync(registered);

        var act = () => _handler.Handle(Command with { UserId = registered.Id }, CancellationToken.None);

        await act.Should().ThrowAsync<UserAlreadyRegisteredException>();
        _externalAuthServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Handle_WhenExternalTokenIsRejected_ShouldThrow_AndKeepGuest()
    {
        GivenPrincipal(null);

        var act = () => _handler.Handle(Command, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidExternalTokenException>();
        ThenGuestIsUntouched();
    }

    [Fact]
    public async Task Handle_WhenSocialAccountBelongsToAnotherUser_ShouldThrow_AndKeepGuest()
    {
        GivenPrincipal(new ExternalUserPrincipal("Google", "sub_1", "owner@gmail.com", null));
        _userRepositoryMock.Setup(r => r.GetByLoginAsync("Google", "sub_1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(User.CreateSocial("owner@gmail.com", "Google", "sub_1", DateTime.UtcNow));

        var act = () => _handler.Handle(Command, CancellationToken.None);

        (await act.Should().ThrowAsync<SocialAccountAlreadyLinkedException>()).Which.Code.Should().Be("SOCIAL_ACCOUNT_ALREADY_LINKED");
        ThenGuestIsUntouched();
    }

    [Fact]
    public async Task Handle_WhenEmailBelongsToAnotherUser_ShouldThrow_AndKeepGuest()
    {
        GivenPrincipal(new ExternalUserPrincipal("Google", "sub_1", "Owner@gmail.com", null));
        _userRepositoryMock.Setup(r => r.ExistsByEmailAsync("owner@gmail.com", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var act = () => _handler.Handle(Command, CancellationToken.None);

        var ex = await act.Should().ThrowAsync<EmailAlreadyInUseException>();
        ex.Which.Code.Should().Be("USER_ALREADY_EXISTS");
        ex.Which.ToString().Should().NotContainEquivalentOf("owner@gmail.com");
        ThenGuestIsUntouched();
    }

    private ConvertGuestSocialCommand Command => new(_guest.Id, "Google", "token");

    private void GivenPrincipal(ExternalUserPrincipal? principal) =>
        _externalAuthServiceMock.Setup(s => s.VerifyTokenAsync(It.IsAny<string>(), "token", It.IsAny<CancellationToken>()))
            .ReturnsAsync(principal);

    private void ThenGuestIsUntouched()
    {
        _guest.IsGuest.Should().BeTrue();
        _guest.UserLogins.Should().BeEmpty();
        _guestConversionServiceMock.VerifyNoOtherCalls();
    }
}
