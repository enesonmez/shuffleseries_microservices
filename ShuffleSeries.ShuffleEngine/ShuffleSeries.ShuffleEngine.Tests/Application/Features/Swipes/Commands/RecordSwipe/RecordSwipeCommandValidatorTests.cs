using ShuffleSeries.Shared.Core.Domain.Enums;
using ShuffleSeries.ShuffleEngine.Application.Features.Swipes.Commands.RecordSwipe;

namespace ShuffleSeries.ShuffleEngine.Tests.Application.Features.Swipes.Commands.RecordSwipe;

public class RecordSwipeCommandValidatorTests
{
    private readonly RecordSwipeCommandValidator _validator = new();

    [Theory]
    [InlineData(true, 1, true, true)]
    [InlineData(true, 2, false, true)]
    [InlineData(true, 3, false, true)]
    [InlineData(false, null, true, true)]
    [InlineData(false, null, false, false)] // nothing happened
    [InlineData(true, null, true, false)]
    [InlineData(false, 1, true, false)]
    [InlineData(true, 0, true, false)]
    [InlineData(true, 4, true, false)]
    public void TheCardAndTheAction_ShouldComeTogether(bool hasCard, int? action, bool newCardShown, bool isValid)
    {
        var command = new RecordSwipeCommand(
            Guid.NewGuid(), Guid.NewGuid(), hasCard ? Guid.NewGuid() : null, (CardSwipeAction?)action, newCardShown);

        _validator.Validate(command).IsValid.Should().Be(isValid);
    }

    [Fact]
    public void EmptyIds_ShouldBeRefused()
    {
        var valid = new RecordSwipeCommand(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), CardSwipeAction.Skipped, true);

        _validator.Validate(valid with { UserId = Guid.Empty }).IsValid.Should().BeFalse();
        _validator.Validate(valid with { IdempotencyKey = Guid.Empty }).IsValid.Should().BeFalse();
        _validator.Validate(valid with { MediaId = Guid.Empty }).IsValid.Should().BeFalse();
    }
}
