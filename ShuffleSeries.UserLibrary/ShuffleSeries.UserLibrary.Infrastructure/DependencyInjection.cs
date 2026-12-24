using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ShuffleSeries.Shared.Core.Domain.Primitives;
using ShuffleSeries.Shared.Core.Domain.Repositories;
using ShuffleSeries.Shared.Core.Infrastructure;
using ShuffleSeries.Shared.Core.Infrastructure.Configuration.RabbitMq;
using ShuffleSeries.Shared.Core.Infrastructure.Health;
using ShuffleSeries.Shared.Core.Infrastructure.Interceptors;
using ShuffleSeries.Shared.Core.Infrastructure.Messaging;
using ShuffleSeries.UserLibrary.Application.Common.Interfaces;
using ShuffleSeries.UserLibrary.Domain.Repositories;
using ShuffleSeries.UserLibrary.Infrastructure.Configuration;
using ShuffleSeries.UserLibrary.Infrastructure.Grpc.Catalog;
using ShuffleSeries.UserLibrary.Infrastructure.Persistence;
using ShuffleSeries.UserLibrary.Infrastructure.Persistence.Repositories;
using ShuffleSeries.UserLibrary.Infrastructure.Services;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.HealthChecks;
using Wolverine.RabbitMQ;

namespace ShuffleSeries.UserLibrary.Infrastructure;

public static class DependencyInjection
{
    public const string InboundQueueName = "shuffleseries.userlibrary.events";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSharedInfrastructure();

        services.AddDbContextPool<UserLibraryDbContext>((sp, options) =>
        {
            options.UseNpgsql(configuration.GetConnectionString("Database"))
                .AddInterceptors(
                    sp.GetRequiredService<AuditableEntityInterceptor>(),
                    sp.GetRequiredService<SoftDeleteInterceptor>(),
                    sp.GetRequiredService<InsertOutboxMessagesInterceptor>());
        });

        services.AddSharedDatabaseHealthCheck<UserLibraryDbContext>();
        services.AddSharedInbox<UserLibraryDbContext>();
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<UserLibraryDbContext>());
        services.AddScoped<ILibraryItemRepository, LibraryItemRepository>();
        services.AddScoped<IMediaSnapshotRepository, MediaSnapshotRepository>();

        services.AddGrpcClient<CatalogGrpc.CatalogGrpcClient>(options =>
            {
                options.Address = new Uri(configuration["CatalogGrpc:Address"]
                    ?? throw new InvalidOperationException("CatalogGrpc:Address is missing from configuration."));
            })
            .ConfigureChannel(options =>
            {
                // The default grows to 2 minutes, during which calls fail although Catalog is back
                options.MaxReconnectBackoff = TimeSpan.FromSeconds(2);
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                EnableMultipleHttp2Connections = true,
                PooledConnectionIdleTimeout = TimeSpan.FromMinutes(5)
            })
            .AddStandardResilienceHandler(options =>
            {
                // Has to fit in the deadline that CatalogClient sets. The first call to a new Catalog pod took 1.3 seconds.
                options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(2);
                options.Retry.MaxRetryAttempts = 1;
                options.Retry.Delay = TimeSpan.FromMilliseconds(200);
            });
        services.AddScoped<ICatalogClient, CatalogClient>();

        services.AddSharedRabbitMqHealthCheck(configuration);
        services.AddHealthChecks()
            .AddWolverine(tags: ["messaging", "wolverine", "ready"]);

        return services;
    }

    public static void AddUserLibraryMessagingTransport(this WolverineOptions opts, IConfiguration configuration)
    {
        opts.UseRabbitMq(factory => factory.ConfigureFrom(configuration))
            .AutoProvision();

        opts.Policies.Add(new IntegrationEventFailurePolicy(DependencyOutage.Matches));

        // Requests saved the same title at once: the loser runs again in a new scope and finds the row.
        // Twice, because it can lose two races: first for the copy of the title, then for the user's own row.
        opts.Policies.OnException<DbUpdateException>()
            .RetryTimes(2);

        opts.ListenToRabbitQueue(InboundQueueName, queue =>
            {
                queue.BindExchange("shuffleseries.catalog");
                queue.BindExchange("shuffleseries.identity");
            })
            .PreFetchCount(32);

        // Strictly IIntegrationEvent, so that domain events never leave the service
        opts.Publish(rule =>
        {
            rule.MessagesImplementing<IIntegrationEvent>()
                .ToRabbitExchange("shuffleseries.userlibrary");
        });
    }
}
