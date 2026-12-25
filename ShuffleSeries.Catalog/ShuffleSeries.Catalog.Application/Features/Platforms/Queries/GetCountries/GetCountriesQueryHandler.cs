using ShuffleSeries.Catalog.Application.Common.Interfaces;
using ShuffleSeries.Catalog.Application.Common.Services;
using ShuffleSeries.Catalog.Domain.Repositories;

namespace ShuffleSeries.Catalog.Application.Features.Platforms.Queries.GetCountries;

public sealed class GetCountriesQueryHandler(
    IPlatformRepository platformRepository,
    ICatalogCacheService cacheService)
{
    public async Task<IReadOnlyList<string>> Handle(GetCountriesQuery request, CancellationToken cancellationToken)
    {
        var platforms = await ActivePlatformReader.GetAsync(platformRepository, cacheService, cancellationToken);

        return platforms.SelectMany(p => p.CountryCodes).Distinct().Order(StringComparer.Ordinal).ToList();
    }
}
