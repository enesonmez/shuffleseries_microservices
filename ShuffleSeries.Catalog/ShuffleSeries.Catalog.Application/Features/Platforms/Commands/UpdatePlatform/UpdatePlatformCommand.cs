namespace ShuffleSeries.Catalog.Application.Features.Platforms.Commands.UpdatePlatform;

public sealed record UpdatePlatformCommand(
    Guid Id,
    string Name,
    string Slug,
    string LogoUrl,
    string InactiveLogoUrl,
    string BaseWebUrl,
    IReadOnlyList<string> CountryCodes,
    string? BaseAppSchemeUrl = null,
    int DisplayOrder = 0,
    string? BrandColorHex = null);
