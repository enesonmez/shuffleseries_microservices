using Moq;
using ShuffleSeries.Shared.Core.Domain.Repositories;
using ShuffleSeries.UserLibrary.Application.Common.Interfaces;
using ShuffleSeries.UserLibrary.Application.Common.Services;
using ShuffleSeries.UserLibrary.Domain.Entities;
using ShuffleSeries.UserLibrary.Domain.Repositories;
using ShuffleSeries.UserLibrary.Tests.Common;

namespace ShuffleSeries.UserLibrary.Tests.Application.Common.Services;

public class MediaSnapshotRefresherTests
{
    private readonly Guid _id = Guid.NewGuid();
    private readonly Mock<IMediaSnapshotRepository> _snapshots = new();
    private readonly Mock<ICatalogClient> _catalog = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    private Task RefreshAsync(params MediaSnapshot[] saved)
    {
        _snapshots.Setup(s => s.GetWithEpisodesAsync(_id, It.IsAny<CancellationToken>())).ReturnsAsync(saved);
        return new MediaSnapshotRefresher(_snapshots.Object, _catalog.Object, _unitOfWork.Object)
            .RefreshAsync(_id, CancellationToken.None);
    }

    [Fact]
    public async Task TitleNobodySaved_ShouldNotAskCatalog()
    {
        await RefreshAsync();

        _catalog.VerifyNoOtherCalls();
        _unitOfWork.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task SavedMovie_ShouldTakeTheLatestDetails_WithoutAskingForEpisodes()
    {
        var movie = TestMedia.Movie(_id);
        var latest = TestMedia.Details("Inception (2010)");
        _catalog.Setup(c => c.FindAsync(_id, It.IsAny<CancellationToken>())).ReturnsAsync(TestMedia.Movie(_id, latest));

        await RefreshAsync(movie);

        movie.Details.Should().Be(latest);
        _catalog.Verify(c => c.GetStandaloneEpisodesAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SeriesWithOnlyAnEpisodeSaved_ShouldRefreshThatEpisode()
    {
        var episode = TestMedia.Episode(Guid.NewGuid(), _id);
        var latest = TestMedia.Details("San Junipero (remastered)");
        _catalog
            .Setup(c => c.GetStandaloneEpisodesAsync(_id, It.IsAny<CancellationToken>()))
            .ReturnsAsync([TestMedia.Episode(episode.Id, _id, latest), TestMedia.Episode(Guid.NewGuid(), _id)]);

        await RefreshAsync(episode);

        episode.Details.Titles["en"].Should().Be("San Junipero (remastered)");
        _catalog.Verify(c => c.FindAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task EpisodeThatLeftTheRoulette_ShouldKeepItsLastDetails()
    {
        var episode = TestMedia.Episode(Guid.NewGuid(), _id);
        var before = episode.Details;
        _catalog.Setup(c => c.GetStandaloneEpisodesAsync(_id, It.IsAny<CancellationToken>())).ReturnsAsync([]);

        await RefreshAsync(episode);

        episode.Details.Should().BeSameAs(before);
    }
}
