namespace ShuffleSeries.Catalog.Application.Common.Models;

public sealed record MediaTaxonomySelection(
    IReadOnlyList<PlatformCountrySelection>? Platforms,
    IReadOnlyList<Guid>? MoodIds,
    IReadOnlyList<Guid>? GenreIds);
