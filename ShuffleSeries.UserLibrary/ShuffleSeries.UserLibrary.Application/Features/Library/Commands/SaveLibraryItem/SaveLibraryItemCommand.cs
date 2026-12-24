using ShuffleSeries.UserLibrary.Domain.Enums;

namespace ShuffleSeries.UserLibrary.Application.Features.Library.Commands.SaveLibraryItem;

/// <summary>Puts a title in the given list: adds it, moves it from the other list, or leaves it when it is already there.</summary>
public sealed record SaveLibraryItemCommand(Guid UserId, Guid MediaId, Guid? MoodId, LibraryStatus Status);
