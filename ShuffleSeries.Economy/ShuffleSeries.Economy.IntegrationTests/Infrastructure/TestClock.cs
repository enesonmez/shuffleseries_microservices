namespace ShuffleSeries.Economy.IntegrationTests.Infrastructure;

/// <summary>Stands still until a test moves it.</summary>
public sealed class TestClock : TimeProvider
{
    private static readonly DateTimeOffset _start = new(DateTime.UtcNow.Date.AddHours(12), TimeSpan.Zero);

    private DateTimeOffset _now = _start;

    public DateTime UtcNow => _now.UtcDateTime;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;

    public void Reset() => _now = _start;
}
