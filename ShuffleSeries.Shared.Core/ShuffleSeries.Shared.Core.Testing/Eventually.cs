using System.Diagnostics;

namespace ShuffleSeries.Shared.Core.Testing;

public static class Eventually
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(30);

    /// <summary>Waits for work that runs in the background, such as an event that is on its way.</summary>
    public static async Task WaitUntilAsync(Func<Task<bool>> condition, string because)
    {
        var stopwatch = Stopwatch.StartNew();
        while (!await condition())
        {
            if (stopwatch.Elapsed > _timeout)
            {
                throw new TimeoutException($"Not within {_timeout.TotalSeconds} seconds: {because}");
            }

            await Task.Delay(100);
        }
    }
}
