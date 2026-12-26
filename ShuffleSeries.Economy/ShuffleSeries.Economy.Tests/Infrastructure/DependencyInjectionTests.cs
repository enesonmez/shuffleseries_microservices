using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShuffleSeries.Economy.Domain.Repositories;
using ShuffleSeries.Economy.Infrastructure;
using ShuffleSeries.Economy.Infrastructure.Persistence;

namespace ShuffleSeries.Economy.Tests.Infrastructure;

public class DependencyInjectionTests
{
    [Fact]
    public void AddInfrastructure_ShouldRegister_DbContextAndRepositories()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Database"] = "Host=localhost;Database=testdb"
            })
            .Build();

        services.AddInfrastructure(configuration);

        services.Any(s => s.ServiceType == typeof(EconomyDbContext)).Should().BeTrue();
        services.Any(s => s.ServiceType == typeof(ITicketWalletRepository)).Should().BeTrue();
        services.Any(s => s.ServiceType == typeof(ITicketRulesRepository)).Should().BeTrue();
        services.Any(s => s.ServiceType == typeof(IInboxIdempotencyService)).Should().BeTrue();
    }
}
