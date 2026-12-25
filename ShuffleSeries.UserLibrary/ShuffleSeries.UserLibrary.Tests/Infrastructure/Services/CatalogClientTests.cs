using Grpc.Core;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using ShuffleSeries.UserLibrary.Domain.Enums;
using ShuffleSeries.UserLibrary.Domain.Exceptions;
using ShuffleSeries.UserLibrary.Domain.Models;
using ShuffleSeries.UserLibrary.Infrastructure.Grpc.Catalog;
using ShuffleSeries.UserLibrary.Infrastructure.Services;

namespace ShuffleSeries.UserLibrary.Tests.Infrastructure.Services;

public class CatalogClientTests
{
    private readonly Mock<CatalogGrpc.CatalogGrpcClient> _grpc = new();

    private CatalogClient Client => new(_grpc.Object, TimeProvider.System, NullLogger<CatalogClient>.Instance);

    [Theory]
    [InlineData(1, LibraryMediaKind.Movie)]
    [InlineData(2, LibraryMediaKind.Series)]
    public async Task FindAsync_Media_ShouldMapEveryField(int mediaType, LibraryMediaKind expectedKind)
    {
        var (id, platformId, moodId, genreId) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var model = new MediaGrpcModel
        {
            Id = id.ToString(),
            MediaType = mediaType,
            PosterUrl = "https://img/poster.jpg",
            BackdropUrl = "https://img/backdrop.jpg",
            ReleaseYear = 2010,
            RuntimeMinutes = 148
        };
        model.MoodIds.Add(moodId.ToString());
        model.GenreIds.Add(genreId.ToString());
        model.PlatformLinks.Add(new PlatformDeepLinkGrpcModel { PlatformId = platformId.ToString(), CountryCode = "TR", WebUrl = "https://web", AppSchemeUrl = "app://x" });
        model.PlatformLinks.Add(new PlatformDeepLinkGrpcModel { PlatformId = platformId.ToString(), CountryCode = "US", WebUrl = "https://web2" });
        model.Translations["tr"] = new LocalizedMediaPayload { Title = "Başlangıç", Overview = "-" };
        SetupMedia(Answer(model));

        var snapshot = await Client.FindAsync(id);

        snapshot!.Id.Should().Be(id);
        snapshot.Kind.Should().Be(expectedKind);
        snapshot.SeriesId.Should().BeNull();
        snapshot.Details.Should().BeEquivalentTo(new MediaDetails(
            new Dictionary<string, string> { ["tr"] = "Başlangıç" },
            "https://img/poster.jpg",
            "https://img/backdrop.jpg",
            2010,
            148,
            [moodId],
            [genreId],
            [new MediaPlatformLink(platformId, "TR", "https://web", "app://x"), new MediaPlatformLink(platformId, "US", "https://web2", null)]));
    }

    [Fact]
    public async Task FindAsync_WhenNoMediaMatches_ShouldTryEpisodes()
    {
        var (id, seriesId) = (Guid.NewGuid(), Guid.NewGuid());
        SetupMedia(Failure<MediaGrpcModel>(StatusCode.NotFound));
        SetupEpisode(Answer(EpisodeModel(id, seriesId)));

        var snapshot = await Client.FindAsync(id);

        snapshot!.Kind.Should().Be(LibraryMediaKind.StandaloneEpisode);
        snapshot.SeriesId.Should().Be(seriesId);
        snapshot.Details.PosterUrl.Should().Be("https://img/series.jpg");
        snapshot.Details.BackdropUrl.Should().BeNull();
        snapshot.Details.RuntimeMinutes.Should().BeNull();
        snapshot.Details.Episode!.SeriesTitles["en"].Should().Be("Black Mirror");
        (snapshot.Details.Episode.SeasonNumber, snapshot.Details.Episode.EpisodeNumber).Should().Be((3, 4));
    }

    [Fact]
    public async Task FindAsync_WhenNothingMatches_ShouldReturnNull()
    {
        SetupMedia(Failure<MediaGrpcModel>(StatusCode.NotFound));
        SetupEpisode(Failure<StandaloneEpisodeGrpcModel>(StatusCode.NotFound));

        (await Client.FindAsync(Guid.NewGuid())).Should().BeNull();
    }

    [Fact]
    public async Task FindAsync_WhenCatalogFails_ShouldThrowUnavailable()
    {
        SetupMedia(Failure<MediaGrpcModel>(StatusCode.Internal));

        var act = () => Client.FindAsync(Guid.NewGuid());

        (await act.Should().ThrowAsync<CatalogUnavailableException>()).Which.Code.Should().Be("CATALOG_UNAVAILABLE");
    }

    [Fact]
    public async Task GetStandaloneEpisodesAsync_ShouldReadEveryPage()
    {
        var seriesId = Guid.NewGuid();
        _grpc
            .Setup(c => c.GetStandaloneEpisodesForRouletteAsync(
                It.IsAny<GetStandaloneEpisodesForRouletteRequest>(), null, It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
            .Returns((GetStandaloneEpisodesForRouletteRequest request, Metadata? _, DateTime? _, CancellationToken _) =>
            {
                request.SeriesId.Should().Be(seriesId.ToString());
                var page = new GetStandaloneEpisodesForRouletteResponse { TotalCount = 150 };
                page.Items.AddRange(Enumerable.Range(0, request.PageNumber == 1 ? 100 : 50)
                    .Select(_ => EpisodeModel(Guid.NewGuid(), seriesId)));
                return Answer(page);
            });

        var episodes = await Client.GetStandaloneEpisodesAsync(seriesId);

        episodes.Should().HaveCount(150);
        _grpc.Invocations.Should().HaveCount(2);
    }

    private static StandaloneEpisodeGrpcModel EpisodeModel(Guid id, Guid seriesId)
    {
        var model = new StandaloneEpisodeGrpcModel
        {
            EpisodeId = id.ToString(),
            SeriesId = seriesId.ToString(),
            SeasonNumber = 3,
            EpisodeNumber = 4,
            SeriesPosterUrl = "https://img/series.jpg",
            ReleaseYear = 2016
        };
        model.Translations["en"] = new LocalizedEpisodePayload { Title = "San Junipero" };
        model.SeriesTranslations["en"] = new LocalizedMediaPayload { Title = "Black Mirror", Overview = "-" };
        return model;
    }

    private void SetupMedia(AsyncUnaryCall<MediaGrpcModel> call) =>
        _grpc.Setup(c => c.GetMediaByIdAsync(It.IsAny<GetMediaByIdRequest>(), null, It.IsAny<DateTime?>(), It.IsAny<CancellationToken>())).Returns(call);

    private void SetupEpisode(AsyncUnaryCall<StandaloneEpisodeGrpcModel> call) =>
        _grpc.Setup(c => c.GetStandaloneEpisodeByIdAsync(It.IsAny<GetStandaloneEpisodeByIdRequest>(), null, It.IsAny<DateTime?>(), It.IsAny<CancellationToken>())).Returns(call);

    private static AsyncUnaryCall<T> Answer<T>(T response) => Call(Task.FromResult(response));

    private static AsyncUnaryCall<T> Failure<T>(StatusCode code) =>
        Call(Task.FromException<T>(new RpcException(new Status(code, "test"))));

    private static AsyncUnaryCall<T> Call<T>(Task<T> response) =>
        new(response, Task.FromResult(new Metadata()), () => Status.DefaultSuccess, () => [], () => { });
}
