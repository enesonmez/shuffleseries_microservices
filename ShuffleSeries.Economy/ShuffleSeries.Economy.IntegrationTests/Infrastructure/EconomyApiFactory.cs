using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Respawn;
using ShuffleSeries.Economy.Infrastructure.Persistence;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace ShuffleSeries.Economy.IntegrationTests.Infrastructure;

public class EconomyApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _dbContainer = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("economy_test_db")
        .WithUsername("postgres")
        .WithPassword("postgres")
        .Build();

    private readonly RabbitMqContainer _rabbitMqContainer = new RabbitMqBuilder()
        .WithImage("rabbitmq:3-management-alpine")
        .WithUsername("guest")
        .WithPassword("guest")
        .Build();

    private NpgsqlConnection _dbConnection = default!;
    private Respawner _respawner = default!;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_dbContainer.StartAsync(), _rabbitMqContainer.StartAsync());

        // Program.cs reads these before the test configuration is applied
        TestJwtGenerator.ConfigureEnvironment();
        Environment.SetEnvironmentVariable("ConnectionStrings__Database", _dbContainer.GetConnectionString());
        Environment.SetEnvironmentVariable("MessageBroker__Host", _rabbitMqContainer.Hostname);
        Environment.SetEnvironmentVariable("MessageBroker__Port", _rabbitMqContainer.GetMappedPublicPort(5672).ToString());
        Environment.SetEnvironmentVariable("MessageBroker__Username", "guest");
        Environment.SetEnvironmentVariable("MessageBroker__Password", "guest");

        _dbConnection = new NpgsqlConnection(_dbContainer.GetConnectionString());
        await _dbConnection.OpenAsync();

        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<EconomyDbContext>();
        await dbContext.Database.MigrateAsync();
        await EconomyDbSeeder.SeedAsync(dbContext);

        _respawner = await Respawner.CreateAsync(_dbConnection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = ["public"],
            TablesToIgnore = ["__EFMigrationsHistory", "TicketRules"]
        });
    }

    public TestClock Clock { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
        });
    }

    public async Task ResetStateAsync()
    {
        Clock.Reset();
        await _respawner.ResetAsync(_dbConnection);

        // The first rules come from the migration and stay; rules added by a test go
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<EconomyDbContext>().TicketRules
            .Where(x => x.CreatedBy != "initial-migration")
            .ExecuteDeleteAsync();
        ForgetCachedRules();
    }

    public void ForgetCachedRules() => ((MemoryCache)Services.GetRequiredService<IMemoryCache>()).Clear();

    public new async Task DisposeAsync()
    {
        await _dbConnection.DisposeAsync();
        await base.DisposeAsync();
        await Task.WhenAll(_dbContainer.DisposeAsync().AsTask(), _rabbitMqContainer.DisposeAsync().AsTask());
    }
}
