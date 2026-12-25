using Google.Protobuf.Collections;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using ShuffleSeries.Shared.Core.Application.Requests;
using ShuffleSeries.Shared.Core.Domain.ValueObjects;
using ShuffleSeries.UserLibrary.Application.Common.Interfaces;
using ShuffleSeries.UserLibrary.Domain.Entities;
using ShuffleSeries.UserLibrary.Domain.Enums;
using ShuffleSeries.UserLibrary.Domain.Exceptions;
using ShuffleSeries.UserLibrary.Domain.Models;
using ShuffleSeries.UserLibrary.Infrastructure.Grpc.Catalog;

namespace ShuffleSeries.UserLibrary.Infrastructure.Services;

internal sealed class CatalogClient(
    CatalogGrpc.CatalogGrpcClient grpcClient,
    TimeProvider timeProvider,
    ILogger<CatalogClient> logger) : ICatalogClient
{
    private const int CatalogSeriesType = 2;

    // A user waits for this. Only the gRPC deadline also covers connecting and DNS: the channel does both before the
    // resilience handler sees the request.
    private static readonly TimeSpan _maxWait = TimeSpan.FromSeconds(3);

    public async Task<MediaSnapshot?> FindAsync(Guid mediaId, CancellationToken cancellationToken = default)
    {
        var id = mediaId.ToString();
        var deadline = NewDeadline();

        var media = await CallAsync(
            () => grpcClient.GetMediaByIdAsync(
                new GetMediaByIdRequest { MediaId = id },
                deadline: deadline,
                cancellationToken: cancellationToken),
            cancellationToken);
        if (media is not null)
        {
            return ToSnapshot(media);
        }

        var episode = await CallAsync(
            () => grpcClient.GetStandaloneEpisodeByIdAsync(
                new GetStandaloneEpisodeByIdRequest { EpisodeId = id },
                deadline: deadline,
                cancellationToken: cancellationToken),
            cancellationToken);
        return episode is null ? null : ToSnapshot(episode);
    }

    public async Task<IReadOnlyList<MediaSnapshot>> GetStandaloneEpisodesAsync(
        Guid seriesId,
        CancellationToken cancellationToken = default)
    {
        List<MediaSnapshot> episodes = [];
        var request = new GetStandaloneEpisodesForRouletteRequest
        {
            PageSize = PaginationRequest.MaxPageSize,
            SeriesId = seriesId.ToString()
        };

        GetStandaloneEpisodesForRouletteResponse? page;
        do
        {
            request.PageNumber++;
            page = await CallAsync(
                () => grpcClient.GetStandaloneEpisodesForRouletteAsync(
                    request,
                    deadline: NewDeadline(),
                    cancellationToken: cancellationToken),
                cancellationToken);
            episodes.AddRange(page?.Items.Select(ToSnapshot) ?? []);
        }
        while (page is { Items.Count: > 0 } && episodes.Count < page.TotalCount);

        return episodes;
    }

    private DateTime NewDeadline() => timeProvider.GetUtcNow().UtcDateTime.Add(_maxWait);

    private async Task<T?> CallAsync<T>(Func<AsyncUnaryCall<T>> call, CancellationToken cancellationToken)
        where T : class
    {
        try
        {
            return await call();
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            return null;
        }
        catch (RpcException ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Catalog gRPC call for {ResponseType} failed with {StatusCode}.", typeof(T).Name, ex.StatusCode);
            throw new CatalogUnavailableException(ex);
        }
    }

    private static MediaSnapshot ToSnapshot(MediaGrpcModel model) =>
        new(
            Guid.Parse(model.Id),
            model.MediaType == CatalogSeriesType ? LibraryMediaKind.Series : LibraryMediaKind.Movie,
            seriesId: null,
            new MediaDetails(
                model.Translations.ToDictionary(t => t.Key, t => t.Value.Title),
                model.PosterUrl,
                model.HasBackdropUrl ? model.BackdropUrl : null,
                model.ReleaseYear,
                model.HasRuntimeMinutes ? model.RuntimeMinutes : null,
                ToGuids(model.MoodIds),
                ToGuids(model.GenreIds),
                ToPlatforms(model.PlatformLinks)));

    private static MediaSnapshot ToSnapshot(StandaloneEpisodeGrpcModel model) =>
        new(
            Guid.Parse(model.EpisodeId),
            LibraryMediaKind.StandaloneEpisode,
            Guid.Parse(model.SeriesId),
            new MediaDetails(
                model.Translations.ToDictionary(t => t.Key, t => t.Value.Title),
                model.SeriesPosterUrl,
                model.HasThumbnailUrl ? model.ThumbnailUrl : null,
                model.ReleaseYear,
                model.HasRuntimeMinutes ? model.RuntimeMinutes : null,
                ToGuids(model.MoodIds),
                ToGuids(model.GenreIds),
                ToPlatforms(model.PlatformLinks),
                new MediaEpisodeDetails(
                    model.SeriesTranslations.ToDictionary(t => t.Key, t => t.Value.Title),
                    model.SeasonNumber,
                    model.EpisodeNumber)));

    private static List<Guid> ToGuids(RepeatedField<string> ids) => [.. ids.Select(Guid.Parse)];

    private static List<MediaPlatformLink> ToPlatforms(RepeatedField<PlatformDeepLinkGrpcModel> links) =>
        [.. links.Select(l => new MediaPlatformLink(
            Guid.Parse(l.PlatformId),
            CountryCode.Normalize(l.CountryCode), // an older Catalog sends none: fail instead of storing a link nobody sees
            l.WebUrl,
            l.HasAppSchemeUrl ? l.AppSchemeUrl : null))];
}
