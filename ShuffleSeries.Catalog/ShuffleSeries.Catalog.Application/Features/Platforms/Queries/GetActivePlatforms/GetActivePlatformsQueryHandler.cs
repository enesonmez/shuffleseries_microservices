using ShuffleSeries.Catalog.Application.Common.Interfaces;
using ShuffleSeries.Catalog.Application.Common.Services;
using ShuffleSeries.Catalog.Application.Features.Platforms.Responses;
using ShuffleSeries.Catalog.Domain.Repositories;
using ShuffleSeries.Shared.Core.Domain.ValueObjects;

namespace ShuffleSeries.Catalog.Application.Features.Platforms.Queries.GetActivePlatforms;

public sealed class GetActivePlatformsQueryHandler
{
    private readonly IPlatformRepository _platformRepository;
    private readonly ICatalogCacheService _cacheService;

    public GetActivePlatformsQueryHandler(
        IPlatformRepository platformRepository,
        ICatalogCacheService cacheService)
    {
        _platformRepository = platformRepository;
        _cacheService = cacheService;
    }

    public async Task<IReadOnlyList<PlatformResponse>> Handle(GetActivePlatformsQuery request, CancellationToken cancellationToken)
    {
        var country = CountryCode.Normalize(request.Country);
        var platforms = await ActivePlatformReader.GetAsync(_platformRepository, _cacheService, cancellationToken);

        return platforms.Where(p => p.CountryCodes.Contains(country)).ToList();
    }
}
