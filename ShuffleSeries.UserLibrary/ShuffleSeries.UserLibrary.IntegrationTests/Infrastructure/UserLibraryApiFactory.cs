using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Respawn;
using ShuffleSeries.UserLibrary.Application.Common.Interfaces;
using ShuffleSeries.UserLibrary.Infrastructure.Persistence;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace ShuffleSeries.UserLibrary.IntegrationTests.Infrastructure;

public class UserLibraryApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    // Program.cs reads these before the test configuration is applied
    static UserLibraryApiFactory()
    {
        Environment.SetEnvironmentVariable("Jwt__Secret", TestJwtGenerator.TestSecret);
        Environment.SetEnvironmentVariable("Jwt__Issuer", TestJwtGenerator.TestIssuer);
        Environment.SetEnvironmentVariable("Jwt__Audience", TestJwtGenerator.TestAudience);
        Environment.SetEnvironmentVariable("Vault__Enabled", "false");
        Environment.SetEnvironmentVariable("Vault__Optional", "true");
    }

    private readonly PostgreSqlContainer _dbContainer = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("shuffleseries_library_test")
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

    public FakeCatalogClient Catalog { get; } = new();

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_dbContainer.StartAsync(), _rabbitMqContainer.StartAsync());

        _dbConnection = new NpgsqlConnection(_dbContainer.GetConnectionString());
        await _dbConnection.OpenAsync();

        using var scope = Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<UserLibraryDbContext>();
        await dbContext.Database.MigrateAsync();
        await UserLibraryDbSeeder.SeedAsync(dbContext);

        _respawner = await Respawner.CreateAsync(_dbConnection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = ["public"],
            TablesToIgnore = ["__EFMigrationsHistory"]
        });
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Database"] = _dbContainer.GetConnectionString(),
                ["MessageBroker:Host"] = _rabbitMqContainer.Hostname,
                ["MessageBroker:Port"] = _rabbitMqContainer.GetMappedPublicPort(5672).ToString(),
                ["MessageBroker:Username"] = "guest",
                ["MessageBroker:Password"] = "guest"
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<ICatalogClient>();
            services.AddSingleton<ICatalogClient>(Catalog);
        });
    }

    public async Task ResetStateAsync()
    {
        Catalog.Reset();
        await _respawner.ResetAsync(_dbConnection);
    }

    public new async Task DisposeAsync()
    {
        await _dbConnection.DisposeAsync();
        await base.DisposeAsync();
        await Task.WhenAll(_dbContainer.DisposeAsync().AsTask(), _rabbitMqContainer.DisposeAsync().AsTask());
    }
}
