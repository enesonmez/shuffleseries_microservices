namespace ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;

/// <summary>Runs work that needs the shuffle store and switches to a fallback while the store cannot be used.</summary>
public interface IShuffleStoreGuard
{
    /// <summary>Only store failures and an unfilled pool lead to the fallback. Every other exception reaches the caller.</summary>
    Task<T> ExecuteAsync<T>(
        Func<CancellationToken, Task<T>> action,
        Func<T> fallback,
        CancellationToken cancellationToken);
}
