using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;

namespace ShuffleSeries.ShuffleEngine.Tests.Common;

internal sealed class TestStoreGuard(bool isStoreDown = false) : IShuffleStoreGuard
{
    public Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> action, Func<T> fallback, CancellationToken cancellationToken) =>
        isStoreDown ? Task.FromResult(fallback()) : action(cancellationToken);
}
