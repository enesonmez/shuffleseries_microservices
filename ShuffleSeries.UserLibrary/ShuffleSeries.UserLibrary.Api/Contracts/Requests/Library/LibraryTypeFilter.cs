using System.Text.Json.Serialization;

namespace ShuffleSeries.UserLibrary.Api.Contracts.Requests.Library;

/// <summary>
/// Values of the <c>type</c> query parameter. Lower-case because Minimal APIs match a query value to a member name
/// case-sensitively. Every value but <see cref="all"/> has the number of its <c>LibraryMediaKind</c>.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<LibraryTypeFilter>))]
public enum LibraryTypeFilter
{
    all = 0,
    movies = 1,
    series = 2,
    episodes = 3
}
