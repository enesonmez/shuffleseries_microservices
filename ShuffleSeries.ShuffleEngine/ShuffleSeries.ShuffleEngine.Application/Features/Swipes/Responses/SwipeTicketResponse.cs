namespace ShuffleSeries.ShuffleEngine.Application.Features.Swipes.Responses;

/// <param name="Spent">False when no ticket was left. The same key can be sent again once there is one.</param>
/// <param name="Total">Tickets the user can spend now: <paramref name="Daily"/> plus <paramref name="Earned"/>.</param>
/// <param name="Daily">What is left of today's tickets. For a guest: what is left of the one-time tickets.</param>
/// <param name="Earned">Tickets that do not expire. They are spent last.</param>
/// <param name="IsUnlimited">True in the honeymoon and with Premium: cards cost nothing.</param>
/// <param name="HoneymoonEndsAtUtc">Set only while the honeymoon runs.</param>
/// <param name="RenewsAtUtc">The next UTC midnight. Empty for a guest, whose tickets are not renewed.</param>
public sealed record SwipeTicketResponse(
    bool Spent,
    int Total,
    int Daily,
    int Earned,
    bool IsUnlimited,
    DateTime? HoneymoonEndsAtUtc,
    DateTime? RenewsAtUtc);
