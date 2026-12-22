using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;

namespace ShuffleSeries.Shared.Core.IntegrationTests.Infrastructure;

/// <summary>
/// Tüm Shared.Core entegrasyon testleri için tek bir gerçek PostgreSQL konteyneri.
/// Her test kendi boş veritabanını alır: testler birbirinin verisini göremez ve paralel/sıra bağımsız çalışır.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .Build();

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    /// <summary>
    /// Yeni, boş bir veritabanına bağlı ve şeması oluşturulmuş bir context döner.
    /// </summary>
    public TContext CreateContext<TContext>(
        Func<DbContextOptions<TContext>, TContext> factory,
        Action<DbContextOptionsBuilder<TContext>>? configure = null)
        where TContext : DbContext
    {
        var connectionString = new NpgsqlConnectionStringBuilder(_container.GetConnectionString())
        {
            Database = $"t_{Guid.NewGuid():N}",
            Pooling = false
        }.ConnectionString;

        var builder = new DbContextOptionsBuilder<TContext>().UseNpgsql(connectionString);
        configure?.Invoke(builder);

        var context = factory(builder.Options);
        context.Database.EnsureCreated();
        return context;
    }
}
