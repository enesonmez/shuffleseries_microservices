using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShuffleSeries.Shared.Core.Domain.Repositories;
using ShuffleSeries.UserLibrary.Application.Common.Interfaces;
using ShuffleSeries.UserLibrary.Domain.Exceptions;
using ShuffleSeries.UserLibrary.Domain.Repositories;
using ShuffleSeries.UserLibrary.Infrastructure;
using ShuffleSeries.UserLibrary.Infrastructure.Configuration;
using ShuffleSeries.UserLibrary.Infrastructure.Persistence;

namespace ShuffleSeries.UserLibrary.Tests.Infrastructure;

public class DependencyInjectionTests
{
    private static ServiceCollection AddInfrastructure(string catalogAddress = "http://localhost:5012")
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Database"] = "Host=localhost;Database=shuffleseries_library",
                ["CatalogGrpc:Address"] = catalogAddress
            })
            .Build();

        services.AddLogging();
        services.AddInfrastructure(configuration);
        return services;
    }

    [Fact]
    public void AddInfrastructure_ShouldRegisterEverythingTheApplicationLayerNeeds()
    {
        var registered = AddInfrastructure().Select(s => s.ServiceType);

        registered.Should().Contain(
        [
            typeof(UserLibraryDbContext),
            typeof(IUnitOfWork),
            typeof(ILibraryItemRepository),
            typeof(IMediaSnapshotRepository),
            typeof(ICatalogClient),
            typeof(IInboxIdempotencyService)
        ]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CatalogOutage_ShouldBeReportedWithinThreeSeconds_AsAnOutage(bool acceptsConnections)
    {
        // Either nothing listens on the port, or something accepts the connection and never answers
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        if (!acceptsConnections)
        {
            listener.Stop();
        }

        await using var provider = AddInfrastructure($"http://127.0.0.1:{port}").BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var catalog = scope.ServiceProvider.GetRequiredService<ICatalogClient>();
        var stopwatch = Stopwatch.StartNew();

        var act = () => catalog.FindAsync(Guid.NewGuid());

        var exception = (await act.Should().ThrowAsync<CatalogUnavailableException>()).Which;
        stopwatch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(3.5));
        DependencyOutage.Matches(exception).Should().BeTrue();
    }
}
