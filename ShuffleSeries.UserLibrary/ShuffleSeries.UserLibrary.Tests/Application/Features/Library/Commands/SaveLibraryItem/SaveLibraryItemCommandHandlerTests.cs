using Moq;
using ShuffleSeries.Shared.Core.Domain.Repositories;
using ShuffleSeries.UserLibrary.Application.Common.Interfaces;
using ShuffleSeries.UserLibrary.Application.Features.Library.Commands.SaveLibraryItem;
using ShuffleSeries.UserLibrary.Domain.Entities;
using ShuffleSeries.UserLibrary.Domain.Enums;
using ShuffleSeries.UserLibrary.Domain.Exceptions;
using ShuffleSeries.UserLibrary.Domain.Repositories;
using ShuffleSeries.UserLibrary.Tests.Common;

namespace ShuffleSeries.UserLibrary.Tests.Application.Features.Library.Commands.SaveLibraryItem;

public class SaveLibraryItemCommandHandlerTests
{
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _mediaId = Guid.NewGuid();
    private readonly Mock<ILibraryItemRepository> _items = new();
    private readonly Mock<IMediaSnapshotRepository> _snapshots = new();
    private readonly Mock<ICatalogClient> _catalog = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    private SaveLibraryItemCommandHandler Handler =>
        new(_items.Object, _snapshots.Object, _catalog.Object, _unitOfWork.Object, TimeProvider.System);

    private SaveLibraryItemCommand Command(Guid? moodId = null, LibraryStatus status = LibraryStatus.Watchlist) =>
        new(_userId, _mediaId, moodId, status);

    [Fact]
    public async Task FirstUserToSaveATitle_ShouldCopyItFromCatalog()
    {
        var media = TestMedia.Movie(_mediaId);
        _catalog.Setup(c => c.FindAsync(_mediaId, It.IsAny<CancellationToken>())).ReturnsAsync(media);

        await Handler.Handle(Command(), CancellationToken.None);

        _snapshots.Verify(s => s.Add(media), Times.Once);
        _items.Verify(i => i.Add(It.Is<LibraryItem>(x =>
            x.UserId == _userId && x.MediaId == _mediaId && x.Status == LibraryStatus.Watchlist)), Times.Once);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TitleSavedBefore_ShouldNotAskCatalog()
    {
        _snapshots.Setup(s => s.GetByIdAsync(_mediaId, It.IsAny<CancellationToken>())).ReturnsAsync(TestMedia.Movie(_mediaId));

        await Handler.Handle(Command(status: LibraryStatus.Watched), CancellationToken.None);

        _items.Verify(i => i.Add(It.Is<LibraryItem>(x => x.Status == LibraryStatus.Watched)), Times.Once);
        _catalog.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task TitleInTheOtherList_ShouldMove_WithoutAnotherRowOrCatalogCall()
    {
        var item = LibraryItem.Create(_userId, _mediaId, LibraryStatus.Watchlist, null, DateTime.UtcNow.AddDays(-1));
        _items.Setup(i => i.GetAsync(_userId, _mediaId, It.IsAny<CancellationToken>())).ReturnsAsync(item);

        await Handler.Handle(Command(status: LibraryStatus.Watched), CancellationToken.None);

        item.Status.Should().Be(LibraryStatus.Watched);
        _items.Verify(i => i.Add(It.IsAny<LibraryItem>()), Times.Never);
        _catalog.VerifyNoOtherCalls();
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UnknownTitle_ShouldThrowNotFound_AndSaveNothing()
    {
        var act = () => Handler.Handle(Command(), CancellationToken.None);

        (await act.Should().ThrowAsync<LibraryMediaNotFoundException>()).Which.Code.Should().Be("LIBRARY_MEDIA_NOT_FOUND");
        _unitOfWork.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Mood_ShouldBeKeptOnlyWhenTheTitleHasIt(bool titleHasMood)
    {
        var moodId = Guid.NewGuid();
        var media = TestMedia.Movie(_mediaId, TestMedia.Details(moodIds: titleHasMood ? moodId : Guid.NewGuid()));
        _snapshots.Setup(s => s.GetByIdAsync(_mediaId, It.IsAny<CancellationToken>())).ReturnsAsync(media);

        await Handler.Handle(Command(moodId), CancellationToken.None);

        _items.Verify(i => i.Add(It.Is<LibraryItem>(x => x.MoodId == (titleHasMood ? moodId : null))), Times.Once);
    }
}
