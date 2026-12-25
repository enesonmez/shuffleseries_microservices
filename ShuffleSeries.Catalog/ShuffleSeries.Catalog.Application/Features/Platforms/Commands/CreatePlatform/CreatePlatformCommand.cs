namespace ShuffleSeries.Catalog.Application.Features.Platforms.Commands.CreatePlatform;

public sealed record CreatePlatformCommand(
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
