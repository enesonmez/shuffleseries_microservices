using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;

namespace ShuffleSeries.ShuffleEngine.Tests.Common;

internal sealed class TestLibraryClient(params Guid[] savedTitles) : ILibraryClient
{
    public Task<IReadOnlyCollection<Guid>> GetSavedTitleIdsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyCollection<Guid>>(savedTitles);
}
