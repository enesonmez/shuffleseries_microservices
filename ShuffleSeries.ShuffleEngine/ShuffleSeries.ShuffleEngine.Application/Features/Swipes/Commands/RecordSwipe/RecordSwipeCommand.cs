using ShuffleSeries.Shared.Core.Domain.Enums;

namespace ShuffleSeries.ShuffleEngine.Application.Features.Swipes.Commands.RecordSwipe;

/// <summary>
/// The card <c>MediaId</c> left the screen because of <c>Action</c>; both are empty for the first card of a spin.
/// The card that took its place costs the ticket.
/// </summary>
public sealed record RecordSwipeCommand(Guid UserId, Guid IdempotencyKey, Guid? MediaId, CardSwipeAction? Action, bool NewCardShown);
