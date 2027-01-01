namespace ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;

public interface ILibraryClient
{
    /// <summary>
    /// Every title in the lists of the user who sent the current request. Empty when the library cannot be reached:
    /// dealing a saved title again is better than dealing none.
    /// </summary>
    Task<IReadOnlyCollection<Guid>> GetSavedTitleIdsAsync(CancellationToken cancellationToken = default);
}
