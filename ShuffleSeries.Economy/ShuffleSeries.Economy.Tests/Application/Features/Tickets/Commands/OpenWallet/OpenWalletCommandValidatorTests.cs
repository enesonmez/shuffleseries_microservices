using ShuffleSeries.Economy.Application.Features.Tickets.Commands.OpenWallet;

namespace ShuffleSeries.Economy.Tests.Application.Features.Tickets.Commands.OpenWallet;

public class OpenWalletCommandValidatorTests
{
    [Fact]
    public void ShouldRequireAUser()
    {
        var validator = new OpenWalletCommandValidator();

        validator.Validate(new OpenWalletCommand(Guid.NewGuid(), IsGuest: true, IsPremium: false)).IsValid.Should().BeTrue();
        validator.Validate(new OpenWalletCommand(Guid.Empty, IsGuest: true, IsPremium: false)).IsValid.Should().BeFalse();
    }
}
