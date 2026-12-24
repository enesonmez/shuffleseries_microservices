using ShuffleSeries.Shared.Core.Application.Requests;
using ShuffleSeries.UserLibrary.Domain.Enums;

namespace ShuffleSeries.UserLibrary.Application.Features.Library.Queries.GetLibrary;

public sealed record GetLibraryQuery(Guid UserId, LibraryStatus Status, string Language) : PaginationRequest
{
    /// <summary><c>null</c> returns every kind.</summary>
    public LibraryMediaKind? Kind { get; init; }
}
