namespace ShuffleSeries.Catalog.Application.Common.Models;

/// <summary>A platform on which a title can be watched in one country.</summary>
public sealed record PlatformCountrySelection(Guid PlatformId, string CountryCode);
