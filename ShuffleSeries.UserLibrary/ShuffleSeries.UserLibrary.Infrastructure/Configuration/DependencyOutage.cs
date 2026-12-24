using Grpc.Core;
using Npgsql;
using ShuffleSeries.UserLibrary.Domain.Exceptions;

namespace ShuffleSeries.UserLibrary.Infrastructure.Configuration;

internal static class DependencyOutage
{
    /// <summary>
    /// True when Catalog or PostgreSQL cannot be reached. An error that Catalog itself answered with is not an outage:
    /// it could repeat forever for one broken title, so that message goes to the dead letter queue after its retries.
    /// </summary>
    public static bool Matches(Exception exception) => exception switch
    {
        CatalogUnavailableException { InnerException: RpcException rpc } =>
            rpc.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded || rpc.Status.DebugException is not null,
        NpgsqlException postgres => postgres.IsTransient,
        _ => false
    };
}
