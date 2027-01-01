using System.Diagnostics.Metrics;

namespace ShuffleSeries.ShuffleEngine.Application.Common.Services;

/// <summary>
/// Drawing cards is free and the client reports which ones it showed. Far more cards drawn than shown means that tickets are bypassed.
/// </summary>
/// <remarks>No user id: every user would become a time series of their own, and it is personal data.</remarks>
public static class ShuffleCardMetrics
{
    public const string MeterName = "ShuffleSeries.ShuffleEngine";
    public const string DrawnName = "shuffle.cards.drawn";
    public const string ShownName = "shuffle.cards.shown";
    public const string SpentTag = "ticket.spent";

    private static readonly Meter _meter = new(MeterName);
    private static readonly Counter<long> _drawn = _meter.CreateCounter<long>(DrawnName, "{card}", "Cards sent to clients.");
    private static readonly Counter<long> _shown = _meter.CreateCounter<long>(ShownName, "{card}", "Cards that clients reported as shown.");

    public static void CountDrawn(int cards) => _drawn.Add(cards);

    /// <summary>A repeated request counts again, so a lost answer makes the number slightly too high.</summary>
    public static void CountShown(bool ticketSpent) => _shown.Add(1, new KeyValuePair<string, object?>(SpentTag, ticketSpent));
}
