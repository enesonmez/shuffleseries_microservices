using ShuffleSeries.UserLibrary.Domain.Entities;

namespace ShuffleSeries.UserLibrary.Domain.Repositories;

public sealed record LibraryEntry(LibraryItem Item, MediaSnapshot Media);
