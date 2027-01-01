using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;

namespace ShuffleSeries.ShuffleEngine.IntegrationTests.Infrastructure;

public sealed class FakeLibraryClient : ILibraryClient
{
    public Guid[] SavedTitles { get; set; } = [];

    public Task<IReadOnlyCollection<Guid>> GetSavedTitleIdsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyCollection<Guid>>(SavedTitles);
}
