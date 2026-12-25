using System.Collections.Concurrent;
using Grpc.Core;
using ShuffleSeries.UserLibrary.Application.Common.Interfaces;
using ShuffleSeries.UserLibrary.Domain.Entities;
using ShuffleSeries.UserLibrary.Domain.Enums;
using ShuffleSeries.UserLibrary.Domain.Exceptions;
using ShuffleSeries.UserLibrary.Domain.Models;

namespace ShuffleSeries.UserLibrary.IntegrationTests.Infrastructure;

public sealed class FakeCatalogClient : ICatalogClient
{
    private readonly ConcurrentDictionary<Guid, (LibraryMediaKind Kind, Guid? SeriesId, MediaDetails Details)> _titles = new();

    public bool IsDown { get; set; }

    public void Reset()
    {
        IsDown = false;
        _titles.Clear();
    }

    public Guid AddMovie(string title, params Guid[] moodIds) => Add(LibraryMediaKind.Movie, null, Details(title, moodIds));

    public Guid AddMovieIn(string country, Guid platformId) =>
        Add(LibraryMediaKind.Movie, null, Details("Inception") with { Platforms = [new MediaPlatformLink(platformId, country, "https://web", null)] });

    public Guid AddSeries(string title) => Add(LibraryMediaKind.Series, null, Details(title));

    public Guid AddEpisode(Guid seriesId, string title) =>
        Add(LibraryMediaKind.StandaloneEpisode, seriesId, Details(title) with
        {
            Episode = new MediaEpisodeDetails(_titles[seriesId].Details.Titles, 1, 1)
        });

    /// <summary>Gives the title a new name, in Turkish as "{title} TR".</summary>
    public void Rename(Guid id, string title) =>
        _titles[id] = _titles[id] with { Details = _titles[id].Details with { Titles = Titles(title) } };

    public void Remove(Guid id) => _titles.TryRemove(id, out _);

    public Task<MediaSnapshot?> FindAsync(Guid mediaId, CancellationToken cancellationToken = default)
    {
        ThrowWhenDown();
        return Task.FromResult(_titles.TryGetValue(mediaId, out var t) ? new MediaSnapshot(mediaId, t.Kind, t.SeriesId, t.Details) : null);
    }

    public Task<IReadOnlyList<MediaSnapshot>> GetStandaloneEpisodesAsync(Guid seriesId, CancellationToken cancellationToken = default)
    {
        ThrowWhenDown();
        return Task.FromResult<IReadOnlyList<MediaSnapshot>>(
        [
            .. _titles
                .Where(t => t.Value.SeriesId == seriesId)
                .Select(t => new MediaSnapshot(t.Key, t.Value.Kind, t.Value.SeriesId, t.Value.Details))
        ]);
    }

    private Guid Add(LibraryMediaKind kind, Guid? seriesId, MediaDetails details)
    {
        var id = Guid.NewGuid();
        _titles[id] = (kind, seriesId, details);
        return id;
    }

    private static MediaDetails Details(string title, params Guid[] moodIds) =>
        new(Titles(title), "https://img/poster.jpg", null, 2020, 100, moodIds, [], []);

    private static Dictionary<string, string> Titles(string title) => new() { ["en"] = title, ["tr"] = $"{title} TR" };

    private void ThrowWhenDown()
    {
        if (IsDown)
        {
            throw new CatalogUnavailableException(new RpcException(new Status(StatusCode.Unavailable, "down")));
        }
    }
}
