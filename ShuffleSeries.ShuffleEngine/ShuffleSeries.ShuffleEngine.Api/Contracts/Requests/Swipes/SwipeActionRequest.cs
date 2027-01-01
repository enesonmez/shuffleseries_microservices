using ShuffleSeries.Shared.Core.Domain.Enums;

namespace ShuffleSeries.ShuffleEngine.Api.Contracts.Requests.Swipes;

/// <param name="IdempotencyKey">A new GUID per swipe. Repeat the request with the same one after any error.</param>
/// <param name="MediaId">The card that left the screen. Leave it out for the first card of a spin.</param>
/// <param name="Action">1 skipped, 2 added to the watchlist, 3 watched. Needed together with MediaId.</param>
/// <param name="NewCardShown">True when another card took its place. That card costs one ticket.</param>
public sealed record SwipeActionRequest(Guid IdempotencyKey, Guid? MediaId, CardSwipeAction? Action, bool NewCardShown);
