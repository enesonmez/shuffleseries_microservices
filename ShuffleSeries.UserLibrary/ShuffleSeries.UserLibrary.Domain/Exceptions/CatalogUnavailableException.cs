using System.Net;
using ShuffleSeries.Shared.Core.Exceptions;

namespace ShuffleSeries.UserLibrary.Domain.Exceptions;

public sealed class CatalogUnavailableException(Exception innerException)
    : CustomException(
        "The title could not be looked up in the catalog. Please try again shortly.",
        HttpStatusCode.ServiceUnavailable,
        "CATALOG_UNAVAILABLE",
        innerException: innerException);
