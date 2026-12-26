using ShuffleSeries.Economy.Application.Features.Tickets.Commands.SpendTicket;

namespace ShuffleSeries.Economy.Tests.Application.Features.Tickets.Commands.SpendTicket;

public class SpendTicketCommandValidatorTests
{
    [Fact]
    public void ShouldRequireAUserAndAKey()
    {
        var validator = new SpendTicketCommandValidator();

        validator.Validate(new SpendTicketCommand(Guid.NewGuid(), false, false, Guid.NewGuid())).IsValid.Should().BeTrue();
        validator.Validate(new SpendTicketCommand(Guid.Empty, false, false, Guid.NewGuid())).IsValid.Should().BeFalse();
        validator.Validate(new SpendTicketCommand(Guid.NewGuid(), false, false, Guid.Empty)).IsValid.Should().BeFalse();
    }
}
