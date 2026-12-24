using ShuffleSeries.UserLibrary.Domain.Enums;

namespace ShuffleSeries.UserLibrary.Application.Features.Library.Commands.RemoveLibraryItem;

public sealed record RemoveLibraryItemCommand(Guid UserId, Guid MediaId, LibraryStatus Status);
