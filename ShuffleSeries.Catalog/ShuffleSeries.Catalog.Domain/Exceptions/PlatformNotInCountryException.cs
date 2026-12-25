using ShuffleSeries.Shared.Core.Exceptions;

namespace ShuffleSeries.Catalog.Domain.Exceptions;

public sealed class PlatformNotInCountryException(string slug, string countryCode)
    : BusinessException("PLATFORM_NOT_IN_COUNTRY", $"Platform '{slug}' does not serve '{countryCode}'.");
