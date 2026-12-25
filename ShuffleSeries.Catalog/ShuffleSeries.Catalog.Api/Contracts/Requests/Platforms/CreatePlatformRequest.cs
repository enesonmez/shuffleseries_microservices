namespace ShuffleSeries.Catalog.Api.Contracts.Requests.Platforms;

public sealed record CreatePlatformRequest(
    string Name,
    string Slug,
    string LogoUrl,
    string InactiveLogoUrl,
    string BaseWebUrl,
    IReadOnlyList<string> CountryCodes,
    string? BaseAppSchemeUrl = null,
    int DisplayOrder = 0,
    bool IsActive = true,
    string? BrandColorHex = null);
