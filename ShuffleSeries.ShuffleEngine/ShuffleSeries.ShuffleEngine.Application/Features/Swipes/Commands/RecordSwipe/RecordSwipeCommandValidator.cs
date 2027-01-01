using FluentValidation;

namespace ShuffleSeries.ShuffleEngine.Application.Features.Swipes.Commands.RecordSwipe;

public sealed class RecordSwipeCommandValidator : AbstractValidator<RecordSwipeCommand>
{
    public RecordSwipeCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).NotEmpty();

        RuleFor(x => x.MediaId)
            .NotEqual(Guid.Empty).WithMessage("MediaId cannot be empty.")
            .NotNull().When(x => x.Action is not null || !x.NewCardShown, ApplyConditionTo.CurrentValidator)
            .WithMessage("MediaId is required with an action, or when no new card was shown.");

        RuleFor(x => x.Action)
            .IsInEnum()
            .NotNull().When(x => x.MediaId is not null, ApplyConditionTo.CurrentValidator)
            .WithMessage("Action is required with a MediaId.");
    }
}
