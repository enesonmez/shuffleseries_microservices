using ShuffleSeries.Catalog.Application.Common.Constants;
using ShuffleSeries.Catalog.Application.Common.Interfaces;
using ShuffleSeries.Catalog.Application.Features.Platforms.Responses;
using ShuffleSeries.Catalog.Domain.Repositories;

namespace ShuffleSeries.Catalog.Application.Common.Services;

public static class ActivePlatformReader
{
    /// <summary>Active platforms of every country from one cache entry; callers filter in memory.</summary>
    public static async Task<IReadOnlyList<PlatformResponse>> GetAsync(
        IPlatformRepository platformRepository,
        ICatalogCacheService cacheService,
        CancellationToken cancellationToken) =>
        await cacheService.GetOrCreateAsync(
            CatalogCacheKeys.Platforms,
            async () =>
            {
                var platforms = await platformRepository.GetActivePlatformsAsync(cancellationToken);

                return platforms
                    .OrderBy(p => p.DisplayOrder)
                    .Select(p => new PlatformResponse(
                        p.Id,
                        p.Name,
                        p.Slug,
                        p.LogoUrl,
                        p.InactiveLogoUrl,
                        p.BaseWebUrl,
                        p.BaseAppSchemeUrl,
                        p.DisplayOrder,
                        p.IsActive,
                        p.CountryCodes,
                        p.BrandColorHex))
                    .ToList();
            },
            CatalogCacheKeys.DefaultMetadataExpiration,
            cancellationToken);
}
