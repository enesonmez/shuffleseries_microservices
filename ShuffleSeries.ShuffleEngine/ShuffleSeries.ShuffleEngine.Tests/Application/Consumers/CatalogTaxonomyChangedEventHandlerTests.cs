using Moq;
using ShuffleSeries.Shared.Core.Domain.Events;
using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;
using ShuffleSeries.ShuffleEngine.Application.Consumers;

namespace ShuffleSeries.ShuffleEngine.Tests.Application.Consumers;

public class CatalogTaxonomyChangedEventHandlerTests
{
    [Fact]
    public async Task Handle_WhenTaxonomyDeleted_ShouldRemoveTaxonomyIndex()
    {
        var moodId = Guid.NewGuid();
        var evt = new CatalogTaxonomyChangedEvent(Guid.NewGuid(), "Mood", moodId, "Deleted", DateTime.UtcNow);

        var inboxMock = new Mock<IInboxIdempotencyService>();
        inboxMock
            .Setup(x => x.ExecuteIdempotentAsync(evt, It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
            .Returns<CatalogTaxonomyChangedEvent, Func<CancellationToken, Task>, CancellationToken>(async (_, action, ct) =>
            {
                await action(ct);
                return true;
            });

        var poolMock = new Mock<IShufflePoolStore>();
        var handler = new CatalogTaxonomyChangedEventHandler(inboxMock.Object, poolMock.Object);

        await handler.Handle(evt, CancellationToken.None);

        poolMock.Verify(x => x.RemoveTaxonomyIndexAsync("Mood", moodId, It.IsAny<CancellationToken>()), Times.Once);
        poolMock.Verify(x => x.ClearWarmMarkerAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("Platform", 1)]
    [InlineData("Mood", 0)]
    [InlineData("Genre", 0)]
    public async Task Handle_WhenTaxonomyUpdated_ShouldOnlyInvalidateWarmMarkerForPlatform(string taxonomyType, int expectedInvalidations)
    {
        var evt = new CatalogTaxonomyChangedEvent(Guid.NewGuid(), taxonomyType, Guid.NewGuid(), "Updated", DateTime.UtcNow);

        var inboxMock = new Mock<IInboxIdempotencyService>();
        inboxMock
            .Setup(x => x.ExecuteIdempotentAsync(evt, It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
            .Returns<CatalogTaxonomyChangedEvent, Func<CancellationToken, Task>, CancellationToken>(async (_, action, ct) =>
            {
                await action(ct);
                return true;
            });

        var poolMock = new Mock<IShufflePoolStore>();
        var handler = new CatalogTaxonomyChangedEventHandler(inboxMock.Object, poolMock.Object);

        await handler.Handle(evt, CancellationToken.None);

        poolMock.Verify(x => x.ClearWarmMarkerAsync(It.IsAny<CancellationToken>()), Times.Exactly(expectedInvalidations));
        poolMock.Verify(x => x.RemoveTaxonomyIndexAsync(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
