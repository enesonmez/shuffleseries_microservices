using System.Net.Sockets;
using Grpc.Core;
using Npgsql;
using ShuffleSeries.UserLibrary.Domain.Exceptions;
using ShuffleSeries.UserLibrary.Infrastructure.Configuration;

namespace ShuffleSeries.UserLibrary.Tests.Infrastructure.Configuration;

public class DependencyOutageTests
{
    [Theory]
    [InlineData(StatusCode.Unavailable, true)]
    [InlineData(StatusCode.DeadlineExceeded, true)]
    [InlineData(StatusCode.Internal, false)]
    public void CatalogAnswer_ShouldCountAsOutage_OnlyWhenCatalogWasNotReached(StatusCode code, bool expected)
    {
        var exception = new CatalogUnavailableException(new RpcException(new Status(code, "test")));

        DependencyOutage.Matches(exception).Should().Be(expected);
    }

    [Fact]
    public void ErrorRaisedOnThisSide_ShouldCountAsOutage()
    {
        // This is how a timeout or an open circuit of the resilience handler arrives
        var status = new Status(StatusCode.Internal, "Error starting gRPC call.", new TimeoutException());

        DependencyOutage.Matches(new CatalogUnavailableException(new RpcException(status))).Should().BeTrue();
    }

    [Fact]
    public void PostgresOutage_ShouldMatch_ButOrdinaryErrorsShouldNot()
    {
        DependencyOutage.Matches(new NpgsqlException("down", new SocketException())).Should().BeTrue();
        DependencyOutage.Matches(new InvalidOperationException()).Should().BeFalse();
    }
}
