using Moq;
using ShuffleSeries.Shared.Core.Domain.Enums;
using ShuffleSeries.Shared.Core.Domain.Primitives;
using ShuffleSeries.ShuffleEngine.Application.Common.Interfaces;
using ShuffleSeries.ShuffleEngine.Application.Features.Swipes.Commands.RecordSwipe;
using ShuffleSeries.ShuffleEngine.Application.Features.Swipes.Responses;
using ShuffleSeries.ShuffleEngine.Domain.Events;
using ShuffleSeries.ShuffleEngine.Domain.Exceptions;
using ShuffleSeries.ShuffleEngine.Tests.Common;

namespace ShuffleSeries.ShuffleEngine.Tests.Application.Features.Swipes.Commands.RecordSwipe;

public class RecordSwipeCommandHandlerTests
{
    private static readonly SwipeTicketResponse _paid = new(true, 2, 2, 0, false, null, null);

    private readonly Mock<IUserShuffleStateStore> _userState = new();
    private readonly Mock<IShuffleOutbox> _outbox = new();
    private readonly Mock<ITicketClient> _tickets = new();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _key = Guid.NewGuid();
    private readonly Guid _mediaId = Guid.NewGuid();

    public RecordSwipeCommandHandlerTests() =>
        _tickets.Setup(x => x.SpendAsync(_key, It.IsAny<CancellationToken>())).ReturnsAsync(_paid);

    [Theory]
    [InlineData(CardSwipeAction.Skipped, true)]
    [InlineData(CardSwipeAction.Watched, true)]
    [InlineData(CardSwipeAction.Skipped, false)]
    [InlineData(CardSwipeAction.AddedToWatchlist, false)]
    public async Task ASwipe_ShouldHoldTheCardBackAndStoreOneEvent_AndCostATicketOnlyWithANewCard(CardSwipeAction action, bool newCardShown)
    {
        var response = await HandleAsync(_mediaId, action, newCardShown);

        response.Ticket.Should().Be(newCardShown ? _paid : null);
        _tickets.Verify(x => x.SpendAsync(_key, It.IsAny<CancellationToken>()), Times.Exactly(newCardShown ? 1 : 0));
        _userState.Verify(x => x.AddToCooldownAsync(_userId, _mediaId, It.IsAny<CancellationToken>()), Times.Once);
        _outbox.Verify(x => x.AddOnceAsync(_key, new CardSwipedDomainEvent(_userId, _mediaId, action), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TheFirstCardOfASpin_ShouldOnlyCostATicket()
    {
        (await HandleAsync(null, null, newCardShown: true)).Ticket.Should().Be(_paid);

        _userState.VerifyNoOtherCalls();
        _outbox.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task WhenTheStoreIsDown_TheTicketShouldStillBeSpent()
    {
        (await HandleAsync(_mediaId, CardSwipeAction.Skipped, newCardShown: true, isStoreDown: true)).Ticket.Should().Be(_paid);

        _outbox.Verify(x => x.AddOnceAsync(_key, It.IsAny<IDomainEvent>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task WhenTicketsAreUnavailable_TheErrorShouldReachTheClient_SoThatItRepeatsTheRequest()
    {
        _tickets
            .Setup(x => x.SpendAsync(_key, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TicketsUnavailableException(new TimeoutException()));

        var act = () => HandleAsync(_mediaId, CardSwipeAction.Skipped, newCardShown: true);

        (await act.Should().ThrowAsync<TicketsUnavailableException>()).Which.Code.Should().Be("TICKETS_UNAVAILABLE");
    }

    private Task<SwipeActionResponse> HandleAsync(Guid? mediaId, CardSwipeAction? action, bool newCardShown, bool isStoreDown = false) =>
        new RecordSwipeCommandHandler(_userState.Object, new TestStoreGuard(isStoreDown), _outbox.Object, _tickets.Object)
            .Handle(new RecordSwipeCommand(_userId, _key, mediaId, action, newCardShown), CancellationToken.None);
}
